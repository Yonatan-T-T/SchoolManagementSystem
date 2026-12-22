using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.FinancePortal.DTOs;
using SMS.Application.Features.FinancePortal.Queries;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FinancePortal.Handlers;

public class FinanceQueryHandlers :
    IRequestHandler<GetFeeStructuresQuery, List<FeeStructureDto>>,
    IRequestHandler<GetCashierDailyCollectionQuery, CashierDailySummaryDto>,
    IRequestHandler<GetPendingDepositSlipsQuery, SMS.Application.Common.Paged<PendingDepositSlipDto>>,
    IRequestHandler<GetAccountsReceivableAgingQuery, AccountsReceivableAgingDto>,
    IRequestHandler<GetRevenueVsWaiversReportQuery, RevenueVsWaiversDto>,
    IRequestHandler<GetStudentLedgerStatementQuery, LedgerStatementDto>,
    IRequestHandler<GetInstallmentPlansQuery, List<InstallmentPlanDto>>,
    IRequestHandler<GetSponsorBillingsQuery, List<SponsorBillingDto>>,
    IRequestHandler<GetPaymentReceiptQuery, DigitalPaymentReceiptDetailDto>
{
    private readonly ISMSDbContext _dbContext;

    public FinanceQueryHandlers(ISMSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<FeeStructureDto>> Handle(GetFeeStructuresQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.FeeStructures
            .AsNoTracking()
            .Include(fs => fs.Program)
            .Include(fs => fs.AcademicCalendarYear)
            .AsQueryable();

        if (request.ProgramId.HasValue)
        {
            query = query.Where(fs => fs.ProgramId == request.ProgramId.Value);
        }

        return await query.Select(fs => new FeeStructureDto(
            fs.Id,
            fs.ProgramId,
            fs.Program.Name,
            fs.AcademicCalendarYearId,
            fs.AcademicCalendarYear.Name,
            fs.PerCreditRate.Amount,
            fs.RegistrationFee.Amount,
            fs.LabFeeRate.Amount,
            fs.LatePenaltyPercentage,
            fs.PerCreditRate.Currency)).ToListAsync(cancellationToken);
    }

    public async Task<CashierDailySummaryDto> Handle(GetCashierDailyCollectionQuery request, CancellationToken cancellationToken)
    {
        DateTime targetDate = request.Date?.Date ?? DateTime.UtcNow.Date;
        DateTime nextDate = targetDate.AddDays(1);

        var query = _dbContext.StudentPayments
            .AsNoTracking()
            .Include(p => p.Student)
                .ThenInclude(s => s.User)
            .Include(p => p.RecordedByUser)
            .Where(p => p.Status == PaymentStatus.Verified && p.CreatedAtUtc >= targetDate && p.CreatedAtUtc < nextDate);

        if (request.CashierUserId.HasValue)
        {
            query = query.Where(p => p.RecordedByUserId == request.CashierUserId.Value || p.VerifiedByUserId == request.CashierUserId.Value);
        }

        var payments = await query.ToListAsync(cancellationToken);

        decimal totalCollected = payments.Sum(p => p.Amount.Amount);
        int count = payments.Count;

        var breakdown = payments
            .GroupBy(p => p.PaymentMethod)
            .Select(g => new PaymentMethodBreakdownDto(g.Key, g.Sum(p => p.Amount.Amount), g.Count()))
            .ToList();

        var recentReceipts = payments.OrderByDescending(p => p.CreatedAtUtc).Take(20).Select(p => new CashierPaymentReceiptDto(
            p.Id,
            p.SerialNumber,
            p.PaymentReference,
            p.Student.StudentIdNumber,
            p.Student.User.FullName,
            p.Amount.Amount,
            p.Amount.Currency,
            p.PaymentMethod,
            p.Status,
            p.CreatedAtUtc,
            p.RecordedByUser != null ? p.RecordedByUser.FullName : "System")).ToList();

        return new CashierDailySummaryDto(
            targetDate,
            totalCollected,
            count,
            SMS.Domain.ValueObjects.Money.DefaultCurrency,
            breakdown,
            recentReceipts);
    }

    public async Task<SMS.Application.Common.Paged<PendingDepositSlipDto>> Handle(GetPendingDepositSlipsQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.StudentPayments
            .AsNoTracking()
            .Include(p => p.Student)
                .ThenInclude(s => s.User)
            .Where(p => p.Status == PaymentStatus.PendingVerification && p.PaymentMethod == PaymentMethod.BankTransfer)
            .OrderBy(p => p.CreatedAtUtc).ThenBy(p => p.Id)
            .Select(p => new PendingDepositSlipDto(
                p.Id,
                p.StudentId,
                p.Student.StudentIdNumber,
                p.Student.User.FullName,
                p.Amount.Amount,
                p.Amount.Currency,
                p.UploadedReferenceNumber,
                p.DepositSlipUrl,
                p.CreatedAtUtc));
        return await SMS.Application.Common.PagingExtensions.ToPagedAsync(query, request.Page, cancellationToken);
    }

    public async Task<AccountsReceivableAgingDto> Handle(GetAccountsReceivableAgingQuery request, CancellationToken cancellationToken)
    {
        var accounts = await _dbContext.FinancialAccounts
            .AsNoTracking()
            .Include(fa => fa.Student)
                .ThenInclude(s => s.User)
            .Include(fa => fa.Student)
                .ThenInclude(s => s.Program)
            .Where(fa => fa.CurrentBalance.Amount > 0)
            .ToListAsync(cancellationToken);

        decimal bucket0_30 = 0m;
        decimal bucket31_60 = 0m;
        decimal bucket61_90 = 0m;
        decimal bucketOver90 = 0m;

        DateTime nowUtc = DateTime.UtcNow;
        var overdueStudents = new List<StudentOutstandingBalanceDto>();

        foreach (var fa in accounts)
        {
            int daysOverdue = Math.Max(0, (int)(nowUtc - fa.LastTransactionAtUtc).TotalDays);
            decimal bal = fa.CurrentBalance.Amount;

            if (daysOverdue <= 30)
                bucket0_30 += bal;
            else if (daysOverdue <= 60)
                bucket31_60 += bal;
            else if (daysOverdue <= 90)
                bucket61_90 += bal;
            else
                bucketOver90 += bal;

            overdueStudents.Add(new StudentOutstandingBalanceDto(
                fa.StudentId,
                fa.Student.StudentIdNumber,
                fa.Student.User.FullName,
                fa.Student.Program.Name,
                bal,
                daysOverdue,
                fa.Student.HasActiveFinancialHold));
        }

        decimal total = bucket0_30 + bucket31_60 + bucket61_90 + bucketOver90;

        return new AccountsReceivableAgingDto(
            total,
            bucket0_30,
            bucket31_60,
            bucket61_90,
            bucketOver90,
            SMS.Domain.ValueObjects.Money.DefaultCurrency,
            overdueStudents.OrderByDescending(s => s.TotalBalance).ToList());
    }

    public async Task<RevenueVsWaiversDto> Handle(GetRevenueVsWaiversReportQuery request, CancellationToken cancellationToken)
    {
        var invoices = await _dbContext.StudentInvoices
            .AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Cancelled)
            .Where(i => request.SemesterId == null || i.SemesterId == request.SemesterId)
            .ToListAsync(cancellationToken);

        decimal totalBilled = invoices.Sum(i => i.TotalTuition.Amount + i.TotalLabFees.Amount + i.TotalRegistrationFees.Amount + i.TotalLatePenalties.Amount);
        decimal totalWaived = invoices.Sum(i => i.TotalDiscounts.Amount);
        decimal totalPaid = invoices.Sum(i => i.AmountPaid.Amount);
        decimal outstanding = Math.Max(0, (totalBilled - totalWaived) - totalPaid);

        decimal netBilled = totalBilled - totalWaived;
        decimal collectionRate = netBilled > 0 ? Math.Round((totalPaid / netBilled) * 100m, 2) : 100.00m;

        return new RevenueVsWaiversDto(
            totalBilled,
            totalPaid,
            totalWaived,
            outstanding,
            collectionRate,
            SMS.Domain.ValueObjects.Money.DefaultCurrency);
    }

    public async Task<LedgerStatementDto> Handle(GetStudentLedgerStatementQuery request, CancellationToken cancellationToken)
    {
        var account = await _dbContext.FinancialAccounts
            .AsNoTracking()
            .Include(fa => fa.Student)
                .ThenInclude(s => s.User)
            .Include(fa => fa.LedgerEntries)
            .FirstOrDefaultAsync(fa => fa.StudentId == request.StudentId, cancellationToken);

        if (account == null)
            throw new KeyNotFoundException("Financial account not found for student.");

        var entries = account.LedgerEntries
            .OrderBy(e => e.TransactionDateUtc)
            .Select(e => new LedgerEntryItemDto(
                e.Id,
                e.TransactionReference,
                e.TransactionType,
                e.DebitAmount,
                e.CreditAmount,
                e.RunningBalance,
                e.Description,
                e.TransactionDateUtc))
            .ToList();

        return new LedgerStatementDto(
            account.Id,
            account.AccountNumber,
            account.StudentId,
            account.Student.StudentIdNumber,
            account.Student.User.FullName,
            account.CurrentBalance.Amount,
            account.TotalDebits.Amount,
            account.TotalCredits.Amount,
            account.CurrentBalance.Currency,
            entries);
    }

    public async Task<List<InstallmentPlanDto>> Handle(GetInstallmentPlansQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.InstallmentPlans
            .AsNoTracking()
            .Include(ip => ip.Rules)
            .AsQueryable();

        if (request.AcademicCalendarYearId.HasValue)
        {
            query = query.Where(ip => ip.AcademicCalendarYearId == request.AcademicCalendarYearId.Value);
        }

        return await query.Select(ip => new InstallmentPlanDto(
            ip.Id,
            ip.Name,
            ip.AcademicCalendarYearId,
            ip.TotalInstallments,
            ip.DownPaymentPercentage,
            ip.GracePeriodDays,
            ip.IsActive,
            ip.Rules.OrderBy(r => r.InstallmentNumber).Select(r => new InstallmentRuleDto(
                r.InstallmentNumber,
                r.PercentageOfTotal,
                r.DueDaysFromSemesterStart)).ToList())).ToListAsync(cancellationToken);
    }

    public async Task<List<SponsorBillingDto>> Handle(GetSponsorBillingsQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.SponsorBillings
            .AsNoTracking()
            .Include(sb => sb.Student)
                .ThenInclude(s => s.User)
            .Include(sb => sb.Semester)
            .AsQueryable();

        if (request.StudentId.HasValue)
        {
            query = query.Where(sb => sb.StudentId == request.StudentId.Value);
        }

        if (request.SemesterId.HasValue)
        {
            query = query.Where(sb => sb.SemesterId == request.SemesterId.Value);
        }

        return await query.Select(sb => new SponsorBillingDto(
            sb.Id,
            sb.SponsorName,
            sb.ContactEmail,
            sb.SponsorType,
            sb.StudentId,
            sb.Student.User.FullName,
            sb.SemesterId,
            sb.Semester.Name,
            sb.CoveragePercentage,
            sb.MaxCoverageAmount.Amount,
            sb.BilledAmount.Amount,
            sb.PaidAmount.Amount,
            sb.MaxCoverageAmount.Currency,
            sb.IsActive)).ToListAsync(cancellationToken);
    }

    public async Task<DigitalPaymentReceiptDetailDto> Handle(GetPaymentReceiptQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.StudentPayments
            .AsNoTracking()
            .Include(p => p.Student)
                .ThenInclude(s => s.User)
            .Include(p => p.Student)
                .ThenInclude(s => s.Program)
            .Include(p => p.RecordedByUser)
            .Include(p => p.VerifiedByUser)
            .AsQueryable();

        if (request.PaymentId.HasValue)
        {
            query = query.Where(p => p.Id == request.PaymentId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(request.SerialNumber))
        {
            string cleanSerial = request.SerialNumber.Trim().ToUpperInvariant();
            query = query.Where(p => p.SerialNumber == cleanSerial);
        }
        else
        {
            throw new ArgumentException("Either PaymentId or SerialNumber must be provided.");
        }

        var payment = await query.FirstOrDefaultAsync(cancellationToken);
        if (payment == null)
            throw new KeyNotFoundException("Payment receipt not found.");

        string cashierName = payment.VerifiedByUser?.FullName ?? payment.RecordedByUser?.FullName ?? "Authorized Cashier";
        string rawSignature = $"{payment.SerialNumber}:{payment.Student.StudentIdNumber}:{payment.Amount.Amount:F2}:{payment.CreatedAtUtc:O}:{payment.Status}";
        string verificationHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawSignature))).ToLowerInvariant();
        string qrVerificationCode = $"SMS-VERIFY:{payment.SerialNumber}:{verificationHash[..16]}";

        return new DigitalPaymentReceiptDetailDto(
            payment.Id,
            payment.SerialNumber,
            payment.PaymentReference,
            payment.Student.StudentIdNumber,
            payment.Student.User.FullName,
            payment.Student.Program.Name,
            payment.Amount.Amount,
            payment.Amount.Currency,
            payment.PaymentMethod,
            payment.Status,
            payment.CreatedAtUtc,
            cashierName,
            verificationHash,
            qrVerificationCode);
    }
}
