using SMS.Domain.Common;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Domain.Entities.Finance;

public class StudentPayment : BaseEntity, IConcurrencyAware
{
    public Guid FinancialAccountId { get; private set; }
    public FinancialAccount FinancialAccount { get; private set; } = null!;

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public string PaymentReference { get; private set; } = string.Empty; // e.g. "PAY-2026-0001"
    public string SerialNumber { get; private set; } = string.Empty; // e.g. "REC-2026-00001"
    public Money Amount { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }

    public string? DepositSlipUrl { get; private set; }
    public string? UploadedReferenceNumber { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.PendingVerification;

    public string? IdempotencyKey { get; private set; }
    public Guid? RecordedByUserId { get; private set; }
    public User? RecordedByUser { get; private set; }

    public Guid? VerifiedByUserId { get; private set; }
    public User? VerifiedByUser { get; private set; }
    public DateTime? VerifiedAtUtc { get; private set; }

    public string? RejectionReason { get; private set; }
    public string? ReversalReason { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    private StudentPayment()
    {
        Amount = Money.Zero();
    }

    public StudentPayment(
        Guid financialAccountId,
        Guid studentId,
        string paymentReference,
        string serialNumber,
        Money amount,
        PaymentMethod paymentMethod,
        string? idempotencyKey = null,
        Guid? recordedByUserId = null,
        string? depositSlipUrl = null,
        string? uploadedReferenceNumber = null)
    {
        if (amount.IsNegative || amount.IsZero)
            throw new ArgumentException("Payment amount must be greater than zero.", nameof(amount));

        FinancialAccountId = financialAccountId;
        StudentId = studentId;
        PaymentReference = paymentReference.Trim().ToUpperInvariant();
        SerialNumber = serialNumber.Trim().ToUpperInvariant();
        Amount = amount;
        PaymentMethod = paymentMethod;
        IdempotencyKey = idempotencyKey?.Trim();
        RecordedByUserId = recordedByUserId;
        DepositSlipUrl = depositSlipUrl?.Trim();
        UploadedReferenceNumber = uploadedReferenceNumber?.Trim();

        // Over-the-counter payments recorded directly by cashier with verified funds can start as verified
        // whereas self-uploaded bank transfers require verification desk review
        Status = (paymentMethod == PaymentMethod.Cash || paymentMethod == PaymentMethod.PosTerminal) && recordedByUserId.HasValue
            ? PaymentStatus.Verified
            : PaymentStatus.PendingVerification;

        if (Status == PaymentStatus.Verified)
        {
            VerifiedByUserId = recordedByUserId;
            VerifiedAtUtc = DateTime.UtcNow;
        }
    }

    public void Verify(Guid cashierUserId)
    {
        if (Status != PaymentStatus.PendingVerification)
            throw new InvalidOperationException($"Cannot verify payment that is currently {Status}.");

        Status = PaymentStatus.Verified;
        VerifiedByUserId = cashierUserId;
        VerifiedAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    /// <summary>For funds confirmed by a payment gateway: nobody at the desk verifies these by hand.</summary>
    public void VerifyAutomatically()
    {
        if (Status != PaymentStatus.PendingVerification)
            throw new InvalidOperationException($"Cannot verify payment that is currently {Status}.");

        Status = PaymentStatus.Verified;
        VerifiedAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    public void Reject(Guid cashierUserId, string reason)
    {
        if (Status != PaymentStatus.PendingVerification)
            throw new InvalidOperationException($"Cannot reject payment that is currently {Status}.");

        Status = PaymentStatus.Rejected;
        VerifiedByUserId = cashierUserId;
        VerifiedAtUtc = DateTime.UtcNow;
        RejectionReason = reason.Trim();
        MarkUpdated();
    }

    public void Reverse(Guid managerUserId, string reason)
    {
        if (Status != PaymentStatus.Verified)
            throw new InvalidOperationException("Only verified payments can be reversed.");

        Status = PaymentStatus.Reversed;
        ReversalReason = reason.Trim();
        MarkUpdated();
    }
}

public class FinancialLedgerEntry : BaseEntity
{
    public Guid FinancialAccountId { get; private set; }
    public FinancialAccount FinancialAccount { get; private set; } = null!;

    public string TransactionReference { get; private set; } = string.Empty;
    public FinancialLedgerEntryType TransactionType { get; private set; }
    public decimal DebitAmount { get; private set; } = 0.00m;
    public decimal CreditAmount { get; private set; } = 0.00m;
    public decimal RunningBalance { get; private set; } = 0.00m;
    public DateTime TransactionDateUtc { get; private set; } = DateTime.UtcNow;
    public string Description { get; private set; } = string.Empty;

    public Guid? CorrelatedInvoiceId { get; private set; }
    public StudentInvoice? CorrelatedInvoice { get; private set; }

    public Guid? CorrelatedPaymentId { get; private set; }
    public StudentPayment? CorrelatedPayment { get; private set; }

    public Guid? CreatedByUserId { get; private set; }

    private FinancialLedgerEntry() { }

    public FinancialLedgerEntry(
        Guid financialAccountId,
        string transactionReference,
        FinancialLedgerEntryType transactionType,
        decimal debitAmount,
        decimal creditAmount,
        decimal runningBalance,
        string description,
        Guid? correlatedInvoiceId = null,
        Guid? correlatedPaymentId = null,
        Guid? createdByUserId = null)
    {
        FinancialAccountId = financialAccountId;
        TransactionReference = transactionReference.Trim();
        TransactionType = transactionType;
        DebitAmount = Math.Round(debitAmount, 2);
        CreditAmount = Math.Round(creditAmount, 2);
        RunningBalance = Math.Round(runningBalance, 2);
        Description = description.Trim();
        CorrelatedInvoiceId = correlatedInvoiceId;
        CorrelatedPaymentId = correlatedPaymentId;
        CreatedByUserId = createdByUserId;
        TransactionDateUtc = DateTime.UtcNow;
    }
}
