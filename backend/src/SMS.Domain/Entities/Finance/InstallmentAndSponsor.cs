using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Domain.Entities.Finance;

public enum InstallmentStatus
{
    Pending = 1,
    PartiallyPaid = 2,
    PaidInFull = 3,
    Overdue = 4
}

public enum SponsorType
{
    Government = 1,
    Corporate = 2,
    Philanthropic = 3,
    InstitutionalScholarship = 4
}

public class InstallmentPlan : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public Guid AcademicCalendarYearId { get; private set; }
    public AcademicCalendarYear AcademicCalendarYear { get; private set; } = null!;

    public int TotalInstallments { get; private set; } = 3;
    public decimal DownPaymentPercentage { get; private set; } = 40.0m;
    public int GracePeriodDays { get; private set; } = 7;
    public bool IsActive { get; private set; } = true;

    public ICollection<InstallmentScheduleRule> Rules { get; private set; } = new List<InstallmentScheduleRule>();

    private InstallmentPlan() { }

    public InstallmentPlan(
        string name,
        Guid academicCalendarYearId,
        int totalInstallments = 3,
        decimal downPaymentPercentage = 40.0m,
        int gracePeriodDays = 7)
    {
        Name = name.Trim();
        AcademicCalendarYearId = academicCalendarYearId;
        TotalInstallments = totalInstallments;
        DownPaymentPercentage = downPaymentPercentage;
        GracePeriodDays = gracePeriodDays;
        IsActive = true;
    }

    public void AddRule(int installmentNumber, decimal percentageOfTotal, int dueDaysFromSemesterStart)
    {
        Rules.Add(new InstallmentScheduleRule(Id, installmentNumber, percentageOfTotal, dueDaysFromSemesterStart));
    }
}

public class InstallmentScheduleRule : BaseEntity
{
    public Guid InstallmentPlanId { get; private set; }
    public InstallmentPlan InstallmentPlan { get; private set; } = null!;

    public int InstallmentNumber { get; private set; }
    public decimal PercentageOfTotal { get; private set; }
    public int DueDaysFromSemesterStart { get; private set; }

    private InstallmentScheduleRule() { }

    public InstallmentScheduleRule(Guid installmentPlanId, int installmentNumber, decimal percentageOfTotal, int dueDaysFromSemesterStart)
    {
        InstallmentPlanId = installmentPlanId;
        InstallmentNumber = installmentNumber;
        PercentageOfTotal = percentageOfTotal;
        DueDaysFromSemesterStart = dueDaysFromSemesterStart;
    }
}

public class InvoiceInstallment : BaseEntity
{
    public Guid StudentInvoiceId { get; private set; }
    public StudentInvoice StudentInvoice { get; private set; } = null!;

    public int InstallmentNumber { get; private set; }
    public DateOnly DueDate { get; private set; }
    public Money AmountDue { get; private set; }
    public Money AmountPaid { get; private set; }
    public InstallmentStatus Status { get; private set; } = InstallmentStatus.Pending;

    private InvoiceInstallment()
    {
        AmountDue = Money.Zero();
        AmountPaid = Money.Zero();
    }

    public InvoiceInstallment(Guid studentInvoiceId, int installmentNumber, DateOnly dueDate, Money amountDue)
    {
        StudentInvoiceId = studentInvoiceId;
        InstallmentNumber = installmentNumber;
        DueDate = dueDate;
        AmountDue = amountDue;
        AmountPaid = Money.Zero(amountDue.Currency);
        Status = InstallmentStatus.Pending;
    }

    public void RecordPayment(Money payment)
    {
        AmountPaid += payment;
        if (AmountPaid >= AmountDue)
        {
            Status = InstallmentStatus.PaidInFull;
        }
        else if (AmountPaid.IsPositive)
        {
            Status = InstallmentStatus.PartiallyPaid;
        }
        MarkUpdated();
    }

    public void MarkOverdue()
    {
        if (Status != InstallmentStatus.PaidInFull)
        {
            Status = InstallmentStatus.Overdue;
            MarkUpdated();
        }
    }
}

public class SponsorBilling : BaseEntity
{
    public string SponsorName { get; private set; } = string.Empty;
    public string ContactEmail { get; private set; } = string.Empty;
    public SponsorType SponsorType { get; private set; }
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;
    public Guid SemesterId { get; private set; }
    public Semester Semester { get; private set; } = null!;

    public decimal CoveragePercentage { get; private set; } = 100.0m;
    public Money MaxCoverageAmount { get; private set; }
    public Money BilledAmount { get; private set; }
    public Money PaidAmount { get; private set; }
    public bool IsActive { get; private set; } = true;

    private SponsorBilling()
    {
        MaxCoverageAmount = Money.Zero();
        BilledAmount = Money.Zero();
        PaidAmount = Money.Zero();
    }

    public SponsorBilling(
        string sponsorName,
        string contactEmail,
        SponsorType sponsorType,
        Guid studentId,
        Guid semesterId,
        decimal coveragePercentage,
        Money maxCoverageAmount)
    {
        SponsorName = sponsorName.Trim();
        ContactEmail = contactEmail.Trim().ToLowerInvariant();
        SponsorType = sponsorType;
        StudentId = studentId;
        SemesterId = semesterId;
        CoveragePercentage = Math.Clamp(coveragePercentage, 0m, 100m);
        MaxCoverageAmount = maxCoverageAmount;
        BilledAmount = Money.Zero(maxCoverageAmount.Currency);
        PaidAmount = Money.Zero(maxCoverageAmount.Currency);
        IsActive = true;
    }

    public void RecordSponsorInvoice(Money amount)
    {
        BilledAmount += amount;
        MarkUpdated();
    }

    public void RecordSponsorPayment(Money amount)
    {
        PaidAmount += amount;
        MarkUpdated();
    }
}
