using SMS.Application.Common.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.FinancePortal.Commands;
using SMS.Application.Features.FinancePortal.DTOs;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Application.Features.FinancePortal.Handlers;

public class FinanceCommandHandlers :
    IRequestHandler<ConfigureFeeStructureCommand, Guid>,
    IRequestHandler<RecordOverTheCounterPaymentCommand, CashierPaymentReceiptDto>,
    IRequestHandler<VerifyBankDepositSlipCommand, bool>,
    IRequestHandler<GenerateSemesterInvoicesCommand, int>,
    IRequestHandler<ApplyFeeWaiverCommand, Guid>,
    IRequestHandler<ProcessRefundCommand, Guid>,
    IRequestHandler<EvaluateFinancialHoldsCommand, int>,
    IRequestHandler<ConfigureInstallmentPlanCommand, Guid>,
    IRequestHandler<ConfigureSponsorBillingCommand, Guid>
{
    private readonly ISMSDbContext _dbContext;
    private readonly SMS.Application.Features.Notifications.INotifier _notifier;
    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public FinanceCommandHandlers(
        ISMSDbContext dbContext,
        SMS.Application.Features.Notifications.INotifier notifier,
        SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _notifier = notifier;
        _institution = institution;
    }

    /// <summary>A school (K-12) bills monthly, so its holds follow what is past due rather than the whole balance.</summary>
    private async Task<bool> IsSchoolAsync(CancellationToken ct) =>
        _institution != null && (await _institution.GetAsync(ct)).Mode == InstitutionMode.K12;

    public async Task<Guid> Handle(ConfigureFeeStructureCommand request, CancellationToken cancellationToken)
    {
        var existing = await _dbContext.FeeStructures
            .FirstOrDefaultAsync(fs => fs.ProgramId == request.ProgramId && fs.AcademicCalendarYearId == request.AcademicCalendarYearId, cancellationToken);

        var perCredit = new Money(request.PerCreditRate, request.Currency);
        var regFee = new Money(request.RegistrationFee, request.Currency);
        var labRate = new Money(request.LabFeeRate, request.Currency);

        if (existing != null)
        {
            existing.Update(perCredit, regFee, labRate, request.LatePenaltyPercentage);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        var feeStructure = new FeeStructure(
            request.ProgramId,
            request.AcademicCalendarYearId,
            perCredit,
            regFee,
            labRate,
            request.LatePenaltyPercentage);

        _dbContext.FeeStructures.Add(feeStructure);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return feeStructure.Id;
    }

    public async Task<CashierPaymentReceiptDto> Handle(RecordOverTheCounterPaymentCommand request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0)
            throw new ArgumentException("Payment amount must be greater than zero.", nameof(request.Amount));

        var student = await _dbContext.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException("Student not found.");

        var finAccount = await _dbContext.FinancialAccounts
            .FirstOrDefaultAsync(fa => fa.StudentId == student.Id, cancellationToken);

        if (finAccount == null)
        {
            finAccount = new FinancialAccount(student.Id, $"ACC-{student.StudentIdNumber}");
            _dbContext.FinancialAccounts.Add(finAccount);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var paymentAmount = new Money(request.Amount, request.Currency);

        // Apply Credit to Financial Account
        finAccount.ApplyCredit(paymentAmount);

        string refNumber = "PAY-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string serialNumber = "REC-" + DateTime.UtcNow.ToString("yyyy") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var payment = new StudentPayment(
            finAccount.Id,
            student.Id,
            refNumber,
            serialNumber,
            paymentAmount,
            request.PaymentMethod,
            request.IdempotencyKey,
            request.CashierUserId,
            null,
            request.TransactionReference);

        // Over-the-counter payments recorded by authorized cashiers are immediately verified
        // Cash/POS payments are already verified by the constructor; other methods are confirmed by the cashier here.
        if (payment.Status == PaymentStatus.PendingVerification)
            payment.Verify(request.CashierUserId);
        _dbContext.StudentPayments.Add(payment);

        // Record Double-Entry Ledger Entry
        var ledgerEntry = new FinancialLedgerEntry(
            finAccount.Id,
            refNumber,
            FinancialLedgerEntryType.PaymentCredit,
            0.00m,
            paymentAmount.Amount,
            finAccount.CurrentBalance.Amount,
            $"Payment received via {request.PaymentMethod}. Ref: {request.TransactionReference ?? serialNumber}",
            null,
            payment.Id,
            request.CashierUserId);

        _dbContext.FinancialLedgerEntries.Add(ledgerEntry);
        await SMS.Application.Features.OnlinePayments.InvoiceAllocation.ApplyPaymentAsync(_dbContext, student.Id, paymentAmount, cancellationToken);

        // AUTOMATED FINANCIAL HOLD LIFTING:
        // The instant balance drops below clearance threshold (e.g. $100), auto-release hold
        await CheckAndAutoReleaseFinancialHold(student, finAccount, cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        var cashierUser = await _dbContext.Users.FindAsync(new object[] { request.CashierUserId }, cancellationToken);

        return new CashierPaymentReceiptDto(
            payment.Id,
            serialNumber,
            refNumber,
            student.StudentIdNumber,
            student.User.FullName,
            paymentAmount.Amount,
            paymentAmount.Currency,
            payment.PaymentMethod,
            payment.Status,
            payment.CreatedAtUtc,
            cashierUser?.FullName ?? "Cashier");
    }

    public async Task<bool> Handle(VerifyBankDepositSlipCommand request, CancellationToken cancellationToken)
    {
        var payment = await _dbContext.StudentPayments
            .Include(p => p.Student)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken);

        if (payment == null)
            throw new KeyNotFoundException("Payment record not found.");

        if (payment.Status != PaymentStatus.PendingVerification)
            throw new InvalidOperationException($"Cannot verify payment with status: {payment.Status}.");

        var finAccount = await _dbContext.FinancialAccounts
            .FirstOrDefaultAsync(fa => fa.Id == payment.FinancialAccountId, cancellationToken);

        if (request.Approved)
        {
            payment.Verify(request.CashierUserId);

            if (finAccount != null)
            {
                finAccount.ApplyCredit(payment.Amount);

                var ledgerEntry = new FinancialLedgerEntry(
                    finAccount.Id,
                    payment.PaymentReference,
                    FinancialLedgerEntryType.PaymentCredit,
                    0.00m,
                    payment.Amount.Amount,
                    finAccount.CurrentBalance.Amount,
                    $"Bank Deposit Slip Verified. Ref: {payment.UploadedReferenceNumber ?? payment.SerialNumber}",
                    null,
                    payment.Id,
                    request.CashierUserId);

                _dbContext.FinancialLedgerEntries.Add(ledgerEntry);
                await SMS.Application.Features.OnlinePayments.InvoiceAllocation.ApplyPaymentAsync(_dbContext, payment.StudentId, payment.Amount, cancellationToken);

                // Auto-lift hold if balance is cleared
                await CheckAndAutoReleaseFinancialHold(payment.Student, finAccount, cancellationToken);
            }
        }
        else
        {
            payment.Reject(request.CashierUserId, request.RejectionReason ?? "Bank transfer deposit could not be reconciled.");
        }

        _notifier.Notify(payment.Student.UserId,
            request.Approved ? "Payment verified" : "Deposit slip rejected",
            request.Approved
                ? $"Your payment of {payment.Amount.Amount:0.00} {payment.Amount.Currency} was verified and applied to your account."
                : $"Your deposit slip was rejected: {request.RejectionReason ?? "it could not be reconciled with the bank statement"}. Please upload a corrected slip.");

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> Handle(GenerateSemesterInvoicesCommand request, CancellationToken cancellationToken)
    {
        var semester = await _dbContext.Semesters
            .FirstOrDefaultAsync(s => s.Id == request.SemesterId, cancellationToken);

        if (semester == null)
            throw new KeyNotFoundException("Semester not found.");

        var enrollments = await _dbContext.Enrollments
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Include(e => e.Student)
                .ThenInclude(s => s.Program)
            .Where(e => e.SemesterId == request.SemesterId && e.Status == EnrollmentStatus.Enrolled)
            .ToListAsync(cancellationToken);

        var studentGroups = enrollments.GroupBy(e => e.StudentId);
        int invoiceCount = 0;

        foreach (var group in studentGroups)
        {
            var studentId = group.Key;
            var student = group.First().Student;

            var existingInvoice = await _dbContext.StudentInvoices
                .FirstOrDefaultAsync(i => i.StudentId == studentId && i.SemesterId == request.SemesterId, cancellationToken);

            if (existingInvoice != null) continue; // Already invoiced

            var finAccount = await _dbContext.FinancialAccounts
                .FirstOrDefaultAsync(fa => fa.StudentId == studentId, cancellationToken);

            if (finAccount == null)
            {
                finAccount = new FinancialAccount(studentId, $"ACC-{student.StudentIdNumber}");
                _dbContext.FinancialAccounts.Add(finAccount);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            var feeStructure = await FeeStructureResolver.ResolveAsync(_dbContext, student.ProgramId, request.SemesterId, cancellationToken);

            decimal rate = feeStructure.PerCreditRate.Amount;
            decimal regFeeAmount = feeStructure.RegistrationFee.Amount;
            string currency = feeStructure.PerCreditRate.Currency;

            int totalCredits = group.Sum(e => e.CourseSection.Course.Credits);
            string invoiceNumber = "INV-" + DateTime.UtcNow.ToString("yyyyMM") + "-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
            DateOnly dueDate = semester.StartDate.AddDays(14); // 2 weeks after start

            var invoice = new StudentInvoice(finAccount.Id, studentId, request.SemesterId, invoiceNumber, dueDate, currency);
            invoice.AddLineItem($"Tuition Charge ({totalCredits} credits @ ${rate}/credit)", totalCredits, new Money(rate, currency), InvoiceItemType.TuitionCredit);
            invoice.AddLineItem("Semester Registration Fee", 1, new Money(regFeeAmount, currency), InvoiceItemType.RegistrationFee);

            invoice.Issue();

            var installmentPlan = await _dbContext.InstallmentPlans
                .Include(ip => ip.Rules)
                .FirstOrDefaultAsync(ip => ip.AcademicCalendarYearId == semester.AcademicCalendarYearId && ip.IsActive, cancellationToken);

            if (installmentPlan != null && installmentPlan.Rules.Any())
            {
                foreach (var rule in installmentPlan.Rules.OrderBy(r => r.InstallmentNumber))
                {
                    var installmentDueDate = semester.StartDate.AddDays(rule.DueDaysFromSemesterStart);
                    var installmentAmount = invoice.NetAmountDue * (rule.PercentageOfTotal / 100.0m);
                    invoice.Installments.Add(new InvoiceInstallment(invoice.Id, rule.InstallmentNumber, installmentDueDate, installmentAmount));
                }
            }

            _dbContext.StudentInvoices.Add(invoice);

            // Apply Debit to Financial Account
            finAccount.ApplyDebit(invoice.NetAmountDue);

            // Record Debit in Ledger
            var ledgerEntry = new FinancialLedgerEntry(
                finAccount.Id,
                invoiceNumber,
                FinancialLedgerEntryType.InvoiceDebit,
                invoice.NetAmountDue.Amount,
                0.00m,
                finAccount.CurrentBalance.Amount,
                $"Semester Tuition & Fees Invoice #{invoiceNumber}",
                invoice.Id,
                null,
                request.GeneratedByUserId);

            _dbContext.FinancialLedgerEntries.Add(ledgerEntry);
            invoiceCount++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return invoiceCount;
    }

    public async Task<Guid> Handle(ApplyFeeWaiverCommand request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students.FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);
        if (student == null)
            throw new KeyNotFoundException("Student not found.");

        var finAccount = await _dbContext.FinancialAccounts.FirstOrDefaultAsync(fa => fa.StudentId == student.Id, cancellationToken);
        if (finAccount == null)
            throw new KeyNotFoundException("Financial account not found.");

        var waiverAmount = new Money(request.Amount, request.Currency);
        var waiverRequest = new FeeWaiverRequest(
            request.StudentId,
            request.SemesterId,
            waiverAmount,
            request.Reason,
            request.SupportingDocUrl);

        waiverRequest.Approve(request.DirectorUserId, "Approved by Finance Director.");
        _dbContext.FeeWaiverRequests.Add(waiverRequest);

        // Credit financial account with waiver
        finAccount.ApplyCredit(waiverAmount);

        // ... and take it off the open invoices, so their status and the revenue report's "waived" figure include it.
        await SMS.Application.Features.SchoolFees.SchoolFeeRules.ApplyWaiverToInvoicesAsync(
            _dbContext, student.Id, request.SemesterId, request.InvoiceId, waiverAmount, request.Reason, cancellationToken);

        string refNumber = "WAV-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var ledgerEntry = new FinancialLedgerEntry(
            finAccount.Id,
            refNumber,
            FinancialLedgerEntryType.WaiverCredit,
            0.00m,
            waiverAmount.Amount,
            finAccount.CurrentBalance.Amount,
            $"Fee Waiver / Scholarship Applied: {request.Reason}",
            null,
            null,
            request.DirectorUserId);

        _dbContext.FinancialLedgerEntries.Add(ledgerEntry);

        // Check if hold can be lifted
        await CheckAndAutoReleaseFinancialHold(student, finAccount, cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return waiverRequest.Id;
    }

    public async Task<Guid> Handle(ProcessRefundCommand request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students.FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);
        if (student == null)
            throw new KeyNotFoundException("Student not found.");

        var finAccount = await _dbContext.FinancialAccounts.FirstOrDefaultAsync(fa => fa.StudentId == student.Id, cancellationToken);
        if (finAccount == null)
            throw new KeyNotFoundException("Financial account not found.");

        var refundAmount = new Money(request.Amount, request.Currency);
        finAccount.ApplyDebit(refundAmount);

        string refNumber = "REF-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var ledgerEntry = new FinancialLedgerEntry(
            finAccount.Id,
            refNumber,
            FinancialLedgerEntryType.RefundDebit,
            refundAmount.Amount,
            0.00m,
            finAccount.CurrentBalance.Amount,
            $"Student Refund Issued: {request.Reason}",
            null,
            null,
            request.ManagerUserId);

        _dbContext.FinancialLedgerEntries.Add(ledgerEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ledgerEntry.Id;
    }

    public async Task<int> Handle(EvaluateFinancialHoldsCommand request, CancellationToken cancellationToken)
    {
        var threshold = new Money(request.ThresholdAmount, request.Currency);

        if (await IsSchoolAsync(cancellationToken))
            return await PlaceSchoolHoldsAsync(threshold, cancellationToken);

        var overdueAccounts = await _dbContext.FinancialAccounts
            .Include(fa => fa.Student)
            .Where(fa => fa.CurrentBalance.Amount > threshold.Amount && !fa.Student.HasActiveFinancialHold)
            .ToListAsync(cancellationToken);

        int holdsPlaced = 0;
        foreach (var fa in overdueAccounts)
        {
            var hold = new FinancialHold(
                fa.StudentId,
                $"Automated Financial Hold: Unpaid balance of {fa.CurrentBalance} exceeds threshold.",
                fa.CurrentBalance,
                threshold,
                placedBySystem: true);

            _dbContext.FinancialHolds.Add(hold);
            fa.Student.SetFinancialHold(true);
            holdsPlaced++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return holdsPlaced;
    }

    /// <summary>
    /// K-12: a hold for fees past their due date, never for a bill that is not due yet. What the hold blocks is the school's choice
    /// (by default nothing; the report card if the school turns that on).
    /// </summary>
    private async Task<int> PlaceSchoolHoldsAsync(Money threshold, CancellationToken cancellationToken)
    {
        var overdue = await SMS.Application.Features.SchoolFees.SchoolFeeRules.OverdueByStudentAsync(_dbContext, null, cancellationToken);
        var owing = overdue.Where(kv => kv.Value > threshold.Amount).Select(kv => kv.Key).ToList();
        var students = await _dbContext.Students.Where(s => owing.Contains(s.Id) && !s.HasActiveFinancialHold).ToListAsync(cancellationToken);

        foreach (var student in students)
        {
            var amount = new Money(overdue[student.Id], threshold.Currency);
            _dbContext.FinancialHolds.Add(new FinancialHold(
                student.Id, $"Automated Financial Hold: School fees of {amount} are past due.", amount, threshold, placedBySystem: true));
            student.SetFinancialHold(true);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return students.Count;
    }

    public async Task<Guid> Handle(ConfigureInstallmentPlanCommand request, CancellationToken cancellationToken)
    {
        var plan = new InstallmentPlan(
            request.Name,
            request.AcademicCalendarYearId,
            request.TotalInstallments,
            request.DownPaymentPercentage,
            request.GracePeriodDays);

        foreach (var rule in request.Rules)
        {
            plan.AddRule(rule.InstallmentNumber, rule.PercentageOfTotal, rule.DueDaysFromSemesterStart);
        }

        _dbContext.InstallmentPlans.Add(plan);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return plan.Id;
    }

    public async Task<Guid> Handle(ConfigureSponsorBillingCommand request, CancellationToken cancellationToken)
    {
        var sponsor = new SponsorBilling(
            request.SponsorName,
            request.ContactEmail,
            request.SponsorType,
            request.StudentId,
            request.SemesterId,
            request.CoveragePercentage,
            new Money(request.MaxCoverageAmount, request.Currency));

        _dbContext.SponsorBillings.Add(sponsor);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return sponsor.Id;
    }

    private async Task CheckAndAutoReleaseFinancialHold(Student student, FinancialAccount finAccount, CancellationToken cancellationToken) =>
        await SMS.Application.Features.OnlinePayments.FinancialHoldRules.ReleaseIfClearedAsync(
            _dbContext, student, finAccount, cancellationToken, byOverdue: await IsSchoolAsync(cancellationToken));
}
