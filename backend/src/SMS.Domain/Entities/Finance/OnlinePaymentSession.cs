using SMS.Domain.Common;
using SMS.Domain.Entities.Students;

namespace SMS.Domain.Entities.Finance;

public enum OnlinePaymentProvider { Chapa = 1, Telebirr = 2 }
public enum OnlinePaymentStatus { Pending = 1, Succeeded = 2, Failed = 3, Cancelled = 4, Expired = 5 }

/// <summary>One attempt to pay through a gateway. The student's balance only changes when this settles as Succeeded.</summary>
public class OnlinePaymentSession : BaseEntity, IConcurrencyAware
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;
    public Guid InitiatedByUserId { get; private set; }
    public OnlinePaymentProvider Provider { get; private set; }
    /// <summary>Our reference, sent to the gateway as tx_ref. Unguessable: it is the only credential on the checkout page.</summary>
    public string TxRef { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "ETB";
    public string? PayerPhone { get; private set; }
    public OnlinePaymentStatus Status { get; private set; } = OnlinePaymentStatus.Pending;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? SettledAtUtc { get; private set; }
    public string? ProviderReference { get; private set; }
    public string? FailureReason { get; private set; }
    public Guid? PaymentId { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    private OnlinePaymentSession() { }

    public OnlinePaymentSession(Guid studentId, Guid initiatedByUserId, OnlinePaymentProvider provider, string txRef, decimal amount, string currency, string? payerPhone)
    {
        StudentId = studentId;
        InitiatedByUserId = initiatedByUserId;
        Provider = provider;
        TxRef = txRef;
        Amount = Math.Round(amount, 2);
        Currency = currency;
        PayerPhone = payerPhone;
        ExpiresAtUtc = DateTime.UtcNow.Add(Lifetime);
    }

    public bool IsOpen => Status == OnlinePaymentStatus.Pending;
    public bool IsPastExpiry(DateTime nowUtc) => nowUtc > ExpiresAtUtc;

    public void Succeed(string providerReference, Guid paymentId)
    {
        if (Status != OnlinePaymentStatus.Pending) throw new InvalidOperationException($"Session is already {Status}.");
        Status = OnlinePaymentStatus.Succeeded; ProviderReference = providerReference; PaymentId = paymentId; SettledAtUtc = DateTime.UtcNow; MarkUpdated();
    }

    public void Close(OnlinePaymentStatus outcome, string? reason)
    {
        if (Status != OnlinePaymentStatus.Pending) throw new InvalidOperationException($"Session is already {Status}.");
        if (outcome == OnlinePaymentStatus.Succeeded || outcome == OnlinePaymentStatus.Pending) throw new ArgumentException("Not a closing outcome.", nameof(outcome));
        Status = outcome; FailureReason = reason; SettledAtUtc = DateTime.UtcNow; MarkUpdated();
    }
}
