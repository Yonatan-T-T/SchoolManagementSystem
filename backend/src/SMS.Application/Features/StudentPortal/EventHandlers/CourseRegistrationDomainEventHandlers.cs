using SMS.Application.Common.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Common.Notifications;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.Events;
using SMS.Domain.ValueObjects;

namespace SMS.Application.Features.StudentPortal.EventHandlers;

public class CourseRegistrationDomainEventHandler :
    INotificationHandler<DomainEventNotification<CourseRegisteredEvent>>,
    INotificationHandler<DomainEventNotification<CourseDroppedEvent>>
{
    private readonly ISMSDbContext _dbContext;

    public CourseRegistrationDomainEventHandler(ISMSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task Handle(DomainEventNotification<CourseRegisteredEvent> notification, CancellationToken cancellationToken)
    {
        var evt = notification.DomainEvent;

        var student = await _dbContext.Students
            .Include(s => s.Program)
            .FirstOrDefaultAsync(s => s.Id == evt.StudentId, cancellationToken);

        if (student == null) return;

        var feeStructure = await FeeStructureResolver.ResolveAsync(_dbContext, student.ProgramId, evt.SemesterId, cancellationToken);

        decimal perCreditRate = feeStructure.PerCreditRate.Amount;
        string currency = feeStructure.PerCreditRate.Currency;
        decimal chargeAmount = evt.Credits * perCreditRate;

        // 1. Locate or create financial account and invoice for student
        var account = await _dbContext.FinancialAccounts
            .FirstOrDefaultAsync(fa => fa.StudentId == evt.StudentId, cancellationToken);

        if (account == null && student != null)
        {
            account = new FinancialAccount(student.Id, $"ACC-{student.StudentIdNumber}", currency);
            _dbContext.FinancialAccounts.Add(account);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        if (account == null) return;

        var invoice = await _dbContext.StudentInvoices
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.StudentId == evt.StudentId && i.SemesterId == evt.SemesterId, cancellationToken);

        if (invoice == null)
        {
            string invoiceNumber = $"INV-{DateTime.UtcNow:yyyyMM}-{Random.Shared.Next(1000, 9999)}";
            invoice = new StudentInvoice(
                account.Id,
                evt.StudentId,
                evt.SemesterId,
                invoiceNumber,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
                currency);

            _dbContext.StudentInvoices.Add(invoice);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        // Add line item for registered credits
        var section = await _dbContext.CourseSections
            .Include(cs => cs.Course)
            .FirstOrDefaultAsync(cs => cs.Id == evt.CourseSectionId, cancellationToken);

        string description = section != null
            ? $"Tuition: {section.Course.Code}-{section.SectionNumber} ({evt.Credits} credit hours @ ${perCreditRate:F2}/hr)"
            : $"Tuition: Course Section ({evt.Credits} credit hours @ ${perCreditRate:F2}/hr)";

        invoice.AddLineItem(
            description,
            evt.Credits,
            new Money(perCreditRate, currency),
            InvoiceItemType.TuitionCredit);

        account.ApplyDebit(new Money(chargeAmount, currency));

        // 2. Post double-entry financial ledger entry
        var debitEntry = new FinancialLedgerEntry(
            account.Id,
            invoice.InvoiceNumber,
            FinancialLedgerEntryType.InvoiceDebit,
            debitAmount: chargeAmount,
            creditAmount: 0m,
            runningBalance: account.CurrentBalance.Amount,
            description: description,
            correlatedInvoiceId: invoice.Id);

        _dbContext.FinancialLedgerEntries.Add(debitEntry);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(DomainEventNotification<CourseDroppedEvent> notification, CancellationToken cancellationToken)
    {
        var evt = notification.DomainEvent;

        var student = await _dbContext.Students
            .Include(s => s.Program)
            .FirstOrDefaultAsync(s => s.Id == evt.StudentId, cancellationToken);

        if (student == null) return;

        var feeStructure = await FeeStructureResolver.ResolveAsync(_dbContext, student.ProgramId, evt.SemesterId, cancellationToken);

        decimal perCreditRate = feeStructure.PerCreditRate.Amount;
        string currency = feeStructure.PerCreditRate.Currency;
        decimal refundAmount = evt.Credits * perCreditRate;

        var invoice = await _dbContext.StudentInvoices
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.StudentId == evt.StudentId && i.SemesterId == evt.SemesterId, cancellationToken);

        var section = await _dbContext.CourseSections
            .Include(cs => cs.Course)
            .FirstOrDefaultAsync(cs => cs.Id == evt.CourseSectionId, cancellationToken);

        string description = section != null
            ? $"Tuition Reversal: Dropped {section.Course.Code}-{section.SectionNumber} ({evt.Credits} credit hours)"
            : $"Tuition Reversal: Dropped Course Section ({evt.Credits} credit hours)";

        if (invoice != null)
        {
            invoice.AddAdjustmentCredit(description, new Money(refundAmount, currency));
        }

        // Apply credit to student account ledger
        var account = await _dbContext.FinancialAccounts
            .FirstOrDefaultAsync(fa => fa.StudentId == evt.StudentId, cancellationToken);

        if (account != null)
        {
            account.ApplyCredit(new Money(refundAmount, currency));

            string refNumber = invoice?.InvoiceNumber ?? $"ADJ-{DateTime.UtcNow:yyyyMMdd}";
            var creditEntry = new FinancialLedgerEntry(
                account.Id,
                refNumber,
                FinancialLedgerEntryType.AdjustmentCredit,
                debitAmount: 0m,
                creditAmount: refundAmount,
                runningBalance: account.CurrentBalance.Amount,
                description: description,
                correlatedInvoiceId: invoice?.Id);

            _dbContext.FinancialLedgerEntries.Add(creditEntry);

            // Auto-release hold if balance has dropped below clearance threshold
            decimal clearanceThreshold = 100.00m;
            if (student != null && student.HasActiveFinancialHold && account.CurrentBalance.Amount <= clearanceThreshold)
            {
                var activeHolds = await _dbContext.FinancialHolds
                    .Where(h => h.StudentId == student.Id && h.IsActive)
                    .ToListAsync(cancellationToken);

                foreach (var hold in activeHolds)
                {
                    hold.AutoRelease(DateTime.UtcNow);
                }

                student.SetFinancialHold(false);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
