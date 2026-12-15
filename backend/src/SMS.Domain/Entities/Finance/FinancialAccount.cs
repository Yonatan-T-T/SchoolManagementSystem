using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.ValueObjects;

namespace SMS.Domain.Entities.Finance;

public class FeeStructure : BaseEntity
{
    public Guid ProgramId { get; private set; }
    public Program Program { get; private set; } = null!;

    public Guid AcademicCalendarYearId { get; private set; }
    public AcademicCalendarYear AcademicCalendarYear { get; private set; } = null!;

    public Money PerCreditRate { get; private set; }
    public Money RegistrationFee { get; private set; }
    public Money LabFeeRate { get; private set; }
    public decimal LatePenaltyPercentage { get; private set; } = 5.0m; // 5% default

    private FeeStructure()
    {
        PerCreditRate = Money.Zero();
        RegistrationFee = Money.Zero();
        LabFeeRate = Money.Zero();
    }

    public FeeStructure(
        Guid programId,
        Guid academicCalendarYearId,
        Money perCreditRate,
        Money registrationFee,
        Money labFeeRate,
        decimal latePenaltyPercentage = 5.0m)
    {
        ProgramId = programId;
        AcademicCalendarYearId = academicCalendarYearId;
        PerCreditRate = perCreditRate;
        RegistrationFee = registrationFee;
        LabFeeRate = labFeeRate;
        LatePenaltyPercentage = latePenaltyPercentage;
    }

    public void Update(Money perCreditRate, Money registrationFee, Money labFeeRate, decimal latePenalty)
    {
        PerCreditRate = perCreditRate;
        RegistrationFee = registrationFee;
        LabFeeRate = labFeeRate;
        LatePenaltyPercentage = latePenalty;
        MarkUpdated();
    }
}

public class FinancialAccount : BaseEntity, IConcurrencyAware
{
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public string AccountNumber { get; private set; } = string.Empty; // e.g. "ACC-STU-001"
    public Money CurrentBalance { get; private set; } = Money.Zero(); // Positive = student owes money, Negative = credit balance
    public Money TotalDebits { get; private set; } = Money.Zero();
    public Money TotalCredits { get; private set; } = Money.Zero();
    public DateTime LastTransactionAtUtc { get; private set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public ICollection<FinancialLedgerEntry> LedgerEntries { get; private set; } = new List<FinancialLedgerEntry>();
    public ICollection<StudentInvoice> Invoices { get; private set; } = new List<StudentInvoice>();
    public ICollection<StudentPayment> Payments { get; private set; } = new List<StudentPayment>();

    private FinancialAccount() { }

    public FinancialAccount(Guid studentId, string accountNumber, string currency = Money.DefaultCurrency)
    {
        StudentId = studentId;
        AccountNumber = accountNumber.Trim().ToUpperInvariant();
        CurrentBalance = Money.Zero(currency);
        TotalDebits = Money.Zero(currency);
        TotalCredits = Money.Zero(currency);
        LastTransactionAtUtc = DateTime.UtcNow;
    }

    public void ApplyDebit(Money amount)
    {
        if (amount.IsNegative)
            throw new ArgumentException("Debit amount must be positive.", nameof(amount));

        TotalDebits += amount;
        CurrentBalance += amount;
        LastTransactionAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    public void ApplyCredit(Money amount)
    {
        if (amount.IsNegative)
            throw new ArgumentException("Credit amount must be positive.", nameof(amount));

        TotalCredits += amount;
        CurrentBalance -= amount;
        LastTransactionAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }
}
