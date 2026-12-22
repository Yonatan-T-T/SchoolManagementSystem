using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Application.Features.OnlinePayments;

/// <summary>
/// The seam to a payment provider. Only a simulated implementation exists today (no merchant agreement with Chapa or
/// Telebirr yet). A real adapter must create the hosted checkout, and when the provider calls our webhook it must
/// verify the transaction server-side with the provider's API before calling <see cref="SettleOnlinePaymentCommand"/>.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>True when no real money moves. The simulated checkout endpoints only work in this mode.</summary>
    bool IsSimulated { get; }
    bool IsEnabled { get; }
    /// <summary>Where to send the payer to pay for this session.</summary>
    string CheckoutUrl(OnlinePaymentProvider provider, string txRef);
}

public record OnlinePaymentDto(Guid Id, string TxRef, string Provider, decimal Amount, string Currency, string Status, DateTime CreatedAtUtc, DateTime ExpiresAtUtc, string? ProviderReference, string? FailureReason, string? ReceiptNumber);
public record InitiatedPaymentDto(string TxRef, string CheckoutUrl);
public record CheckoutDto(string TxRef, string Provider, decimal Amount, string Currency, string Status, DateTime ExpiresAtUtc, bool Simulated);
public record PaymentOptionsDto(bool Enabled, bool Simulated, decimal OutstandingBalance, string Currency, string[] Providers);

public record InitiateOnlinePaymentCommand(Guid StudentId, Guid ActorUserId, OnlinePaymentProvider Provider, decimal Amount, string? Phone) : IRequest<InitiatedPaymentDto>;
public record GetPaymentOptionsQuery(Guid StudentId) : IRequest<PaymentOptionsDto>;
public record ListOnlinePaymentsQuery(Guid StudentId) : IRequest<List<OnlinePaymentDto>>;
public record GetCheckoutQuery(string TxRef) : IRequest<CheckoutDto>;
/// <summary>Called when the gateway reports an outcome. Idempotent: a session settles once.</summary>
public record SettleOnlinePaymentCommand(string TxRef, OnlinePaymentStatus Outcome, string? ProviderReference, string? Reason) : IRequest<OnlinePaymentDto>;

public class InitiateOnlinePaymentValidator : AbstractValidator<InitiateOnlinePaymentCommand>
{
    private static readonly Regex Phone = new(@"^(\+251|0)?[79]\d{8}$", RegexOptions.Compiled);
    public InitiateOnlinePaymentValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(1_000_000);
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.Phone).Must(p => p == null || Phone.IsMatch(p.Replace(" ", ""))).WithMessage("Enter an Ethiopian mobile number such as 0911234567.");
        RuleFor(x => x.Phone).NotEmpty().When(x => x.Provider == OnlinePaymentProvider.Telebirr).WithMessage("Telebirr needs the phone number of your Telebirr wallet.");
    }
}

public class OnlinePaymentHandlers :
    IRequestHandler<InitiateOnlinePaymentCommand, InitiatedPaymentDto>,
    IRequestHandler<GetPaymentOptionsQuery, PaymentOptionsDto>,
    IRequestHandler<ListOnlinePaymentsQuery, List<OnlinePaymentDto>>,
    IRequestHandler<GetCheckoutQuery, CheckoutDto>,
    IRequestHandler<SettleOnlinePaymentCommand, OnlinePaymentDto>
{
    private const int MaxOpenSessions = 3;
    private readonly ISMSDbContext _db;
    private readonly IPaymentGateway _gateway;
    private readonly INotifier _notifier;
    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public OnlinePaymentHandlers(ISMSDbContext db, IPaymentGateway gateway, INotifier notifier, SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _db = db; _gateway = gateway; _notifier = notifier; _institution = institution;
    }

    private async Task<decimal> OutstandingAsync(Guid studentId, CancellationToken ct) =>
        Math.Max(0, await _db.FinancialAccounts.Where(a => a.StudentId == studentId).Select(a => a.CurrentBalance.Amount).FirstOrDefaultAsync(ct));

    public async Task<PaymentOptionsDto> Handle(GetPaymentOptionsQuery r, CancellationToken ct) =>
        new(_gateway.IsEnabled, _gateway.IsSimulated, await OutstandingAsync(r.StudentId, ct), Money.DefaultCurrency, Enum.GetNames<OnlinePaymentProvider>());

    public async Task<InitiatedPaymentDto> Handle(InitiateOnlinePaymentCommand r, CancellationToken ct)
    {
        if (!_gateway.IsEnabled) throw new InvalidOperationException("Online payment is not available right now. Please pay at the cashier or upload a deposit slip.");

        var outstanding = await OutstandingAsync(r.StudentId, ct);
        if (outstanding <= 0) throw new InvalidOperationException("You have no outstanding balance to pay.");
        if (r.Amount > outstanding) throw new InvalidOperationException($"The amount cannot exceed your outstanding balance ({outstanding:N2} {Money.DefaultCurrency}).");

        var now = DateTime.UtcNow;
        var open = await _db.OnlinePaymentSessions.CountAsync(s => s.StudentId == r.StudentId && s.Status == OnlinePaymentStatus.Pending && s.ExpiresAtUtc > now, ct);
        if (open >= MaxOpenSessions) throw new InvalidOperationException("You have several unfinished online payments. Finish or wait for them to expire (30 minutes) before starting another.");

        var txRef = $"SMS-{r.Provider.ToString().ToUpperInvariant()}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}";
        var phone = r.Phone?.Replace(" ", "");
        _db.OnlinePaymentSessions.Add(new OnlinePaymentSession(r.StudentId, r.ActorUserId, r.Provider, txRef, r.Amount, Money.DefaultCurrency, phone));
        await _db.SaveChangesAsync(ct);
        return new InitiatedPaymentDto(txRef, _gateway.CheckoutUrl(r.Provider, txRef));
    }

    public async Task<List<OnlinePaymentDto>> Handle(ListOnlinePaymentsQuery r, CancellationToken ct)
    {
        var rows = await _db.OnlinePaymentSessions.AsNoTracking().Where(s => s.StudentId == r.StudentId)
            .OrderByDescending(s => s.CreatedAtUtc).Take(20).ToListAsync(ct);
        var ids = rows.Where(s => s.PaymentId != null).Select(s => s.PaymentId!.Value).ToList();
        var receipts = await _db.StudentPayments.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.SerialNumber, ct);
        var now = DateTime.UtcNow;
        return rows.Select(s => ToDto(s, s.PaymentId != null && receipts.TryGetValue(s.PaymentId.Value, out var n) ? n : null, now)).ToList();
    }

    public async Task<CheckoutDto> Handle(GetCheckoutQuery r, CancellationToken ct)
    {
        var s = await _db.OnlinePaymentSessions.AsNoTracking().FirstOrDefaultAsync(x => x.TxRef == r.TxRef, ct)
            ?? throw new KeyNotFoundException("This payment link is not valid.");
        return new CheckoutDto(s.TxRef, s.Provider.ToString(), s.Amount, s.Currency, EffectiveStatus(s, DateTime.UtcNow).ToString(), s.ExpiresAtUtc, _gateway.IsSimulated);
    }

    public async Task<OnlinePaymentDto> Handle(SettleOnlinePaymentCommand r, CancellationToken ct)
    {
        var s = await _db.OnlinePaymentSessions.FirstOrDefaultAsync(x => x.TxRef == r.TxRef, ct)
            ?? throw new KeyNotFoundException("This payment link is not valid.");
        var now = DateTime.UtcNow;

        // Already settled (a repeated webhook or a double click): report the stored result, change nothing.
        if (!s.IsOpen) return await ToDtoAsync(s, now, ct);

        if (s.IsPastExpiry(now))
        {
            s.Close(OnlinePaymentStatus.Expired, "The payment window closed before payment was confirmed.");
            await _db.SaveChangesAsync(ct);
            return await ToDtoAsync(s, now, ct);
        }

        if (r.Outcome != OnlinePaymentStatus.Succeeded)
        {
            s.Close(r.Outcome, r.Reason);
            await _db.SaveChangesAsync(ct);
            return await ToDtoAsync(s, now, ct);
        }

        var student = await _db.Students.FirstAsync(x => x.Id == s.StudentId, ct);
        var account = await _db.FinancialAccounts.FirstOrDefaultAsync(a => a.StudentId == s.StudentId, ct);
        if (account == null)
        {
            account = new FinancialAccount(student.Id, $"ACC-{student.StudentIdNumber}");
            _db.FinancialAccounts.Add(account);
        }

        var amount = new Money(s.Amount, s.Currency);
        account.ApplyCredit(amount);

        var providerRef = r.ProviderReference ?? s.TxRef;
        var serial = "REC-" + now.ToString("yyyy") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var method = s.Provider == OnlinePaymentProvider.Chapa ? PaymentMethod.Chapa : PaymentMethod.Telebirr;
        var payment = new StudentPayment(account.Id, student.Id, s.TxRef, serial, amount, method, idempotencyKey: s.TxRef, uploadedReferenceNumber: providerRef);
        payment.VerifyAutomatically();
        _db.StudentPayments.Add(payment);
        _db.FinancialLedgerEntries.Add(new FinancialLedgerEntry(account.Id, s.TxRef, FinancialLedgerEntryType.PaymentCredit, 0m, amount.Amount,
            account.CurrentBalance.Amount, $"Online payment via {s.Provider}. Ref: {providerRef}", null, payment.Id, null));

        await InvoiceAllocation.ApplyPaymentAsync(_db, student.Id, amount, ct);
        bool school = _institution != null && (await _institution.GetAsync(ct)).Mode == SMS.Domain.Enums.InstitutionMode.K12;
        await FinancialHoldRules.ReleaseIfClearedAsync(_db, student, account, ct, byOverdue: school);
        s.Succeed(providerRef, payment.Id);
        _notifier.Notify(student.UserId, "Payment received", $"We received {amount.Amount:N2} {amount.Currency} via {s.Provider}. Receipt {serial}.");

        await _db.SaveChangesAsync(ct);
        return ToDto(s, serial, now);
    }

    private async Task<OnlinePaymentDto> ToDtoAsync(OnlinePaymentSession s, DateTime now, CancellationToken ct)
    {
        string? receipt = s.PaymentId == null ? null : await _db.StudentPayments.Where(p => p.Id == s.PaymentId).Select(p => p.SerialNumber).FirstOrDefaultAsync(ct);
        return ToDto(s, receipt, now);
    }

    /// <summary>A pending session past its expiry reads as Expired even before anything has closed it.</summary>
    private static OnlinePaymentStatus EffectiveStatus(OnlinePaymentSession s, DateTime now) =>
        s.IsOpen && s.IsPastExpiry(now) ? OnlinePaymentStatus.Expired : s.Status;

    private static OnlinePaymentDto ToDto(OnlinePaymentSession s, string? receipt, DateTime now) =>
        new(s.Id, s.TxRef, s.Provider.ToString(), s.Amount, s.Currency, EffectiveStatus(s, now).ToString(), s.CreatedAtUtc, s.ExpiresAtUtc, s.ProviderReference, s.FailureReason, receipt);
}

/// <summary>Shared by every path that credits an account: a balance at or below the threshold lifts the financial hold.</summary>
public static class FinancialHoldRules
{
    public const decimal ClearanceThreshold = 100.00m;

    /// <param name="byOverdue">
    /// A school (K-12) places holds on what is past due, not on the whole balance, so it lifts them the same way: a family that has paid
    /// every overdue bill is cleared even while next month's bill is still open.
    /// </param>
    public static async Task ReleaseIfClearedAsync(ISMSDbContext db, SMS.Domain.Entities.Students.Student student, FinancialAccount account, CancellationToken ct, bool byOverdue = false)
    {
        if (!student.HasActiveFinancialHold) return;
        if (byOverdue)
        {
            var overdue = await SMS.Application.Features.SchoolFees.SchoolFeeRules.OverdueByStudentAsync(db, new[] { student.Id }, ct);
            if (overdue.GetValueOrDefault(student.Id) > ClearanceThreshold) return;
        }
        else if (account.CurrentBalance.Amount > ClearanceThreshold) return;
        var holds = await db.FinancialHolds.Where(h => h.StudentId == student.Id && h.IsActive).ToListAsync(ct);
        foreach (var h in holds) h.AutoRelease(DateTime.UtcNow);
        student.SetFinancialHold(false);
    }
}

/// <summary>Applies money received to the student's open invoices, oldest due date first, so invoice status tracks real payments.</summary>
public static class InvoiceAllocation
{
    public static async Task ApplyPaymentAsync(ISMSDbContext db, Guid studentId, Money payment, CancellationToken ct)
    {
        decimal left = payment.Amount;
        if (left <= 0) return;

        var open = await db.StudentInvoices
            .Where(i => i.StudentId == studentId && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.PaidInFull)
            .OrderBy(i => i.DueDate)
            .ToListAsync(ct);

        foreach (var inv in open)
        {
            decimal due = inv.NetAmountDue.Amount - inv.AmountPaid.Amount;
            if (due <= 0) continue;
            decimal take = Math.Min(due, left);
            inv.RecordPayment(new Money(take, payment.Currency));
            left -= take;
            if (left <= 0) break;
        }
    }
}
