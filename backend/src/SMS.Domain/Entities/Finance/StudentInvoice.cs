using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Domain.Entities.Finance;

public class StudentInvoice : BaseEntity, IConcurrencyAware
{
    public Guid FinancialAccountId { get; private set; }
    public FinancialAccount FinancialAccount { get; private set; } = null!;

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public Guid SemesterId { get; private set; }
    public Semester Semester { get; private set; } = null!;

    public string InvoiceNumber { get; private set; } = string.Empty; // e.g. "INV-2026-0001"
    public DateOnly DueDate { get; private set; }
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Draft;

    public Money TotalTuition { get; private set; } = Money.Zero();
    public Money TotalLabFees { get; private set; } = Money.Zero();
    public Money TotalRegistrationFees { get; private set; } = Money.Zero();
    public Money TotalDiscounts { get; private set; } = Money.Zero();
    public Money TotalLatePenalties { get; private set; } = Money.Zero();
    public Money NetAmountDue { get; private set; } = Money.Zero();
    public Money AmountPaid { get; private set; } = Money.Zero();

    /// <summary>K-12 monthly bill: the first day of the month it is for. Null for a university semester invoice.</summary>
    public DateOnly? BillingMonth { get; private set; }

    /// <summary>K-12 monthly bill: the grade the pupil was billed for (their class that month), not their current grade.</summary>
    public Guid? BillingProgramId { get; private set; }

    public byte[] RowVersion { get; set; } = [];

    public ICollection<InvoiceLineItem> LineItems { get; private set; } = new List<InvoiceLineItem>();
    public ICollection<InvoiceInstallment> Installments { get; private set; } = new List<InvoiceInstallment>();

    private StudentInvoice() { }

    public StudentInvoice(
        Guid financialAccountId,
        Guid studentId,
        Guid semesterId,
        string invoiceNumber,
        DateOnly dueDate,
        string currency = Money.DefaultCurrency)
    {
        FinancialAccountId = financialAccountId;
        StudentId = studentId;
        SemesterId = semesterId;
        InvoiceNumber = invoiceNumber.Trim().ToUpperInvariant();
        DueDate = dueDate;
        Status = InvoiceStatus.Draft;
        TotalTuition = Money.Zero(currency);
        TotalLabFees = Money.Zero(currency);
        TotalRegistrationFees = Money.Zero(currency);
        TotalDiscounts = Money.Zero(currency);
        TotalLatePenalties = Money.Zero(currency);
        NetAmountDue = Money.Zero(currency);
        AmountPaid = Money.Zero(currency);
    }

    /// <summary>Marks a new invoice as the monthly bill of a grade for one month.</summary>
    public void ForMonth(DateOnly month, Guid gradeProgramId)
    {
        if (LineItems.Count > 0 || Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only a new bill can be set to a month.");
        BillingMonth = new DateOnly(month.Year, month.Month, 1);
        BillingProgramId = gradeProgramId;
    }

    public decimal UnpaidAmount() => Math.Max(0m, NetAmountDue.Amount - AmountPaid.Amount);

    public void AddLineItem(string description, int quantity, Money unitPrice, InvoiceItemType itemType)
    {
        if (Status == InvoiceStatus.Cancelled || Status == InvoiceStatus.PaidInFull)
            throw new InvalidOperationException($"Cannot add items to invoice with status: {Status}.");

        var item = new InvoiceLineItem(Id, description, quantity, unitPrice, itemType);
        LineItems.Add(item);
        RecalculateTotals();
    }

    public void AddAdjustmentCredit(string description, Money amount)
    {
        if (Status == InvoiceStatus.Cancelled || Status == InvoiceStatus.PaidInFull)
            throw new InvalidOperationException($"Cannot add adjustment to invoice with status: {Status}.");

        var item = new InvoiceLineItem(Id, description, 1, amount, InvoiceItemType.DiscountWaiver);
        LineItems.Add(item);
        RecalculateTotals();
    }

    public void ClearLineItems()
    {
        if (Status == InvoiceStatus.Cancelled || Status == InvoiceStatus.PaidInFull)
            throw new InvalidOperationException($"Cannot modify invoice with status: {Status}.");

        LineItems.Clear();
        RecalculateTotals();
    }

    public void RecalculateTotals()
    {
        var currency = NetAmountDue.Currency;
        var tuition = Money.Zero(currency);
        var lab = Money.Zero(currency);
        var reg = Money.Zero(currency);
        var discount = Money.Zero(currency);
        var late = Money.Zero(currency);

        foreach (var item in LineItems)
        {
            switch (item.ItemType)
            {
                case InvoiceItemType.TuitionCredit:
                    tuition += item.TotalAmount;
                    break;
                case InvoiceItemType.LabFee:
                    lab += item.TotalAmount;
                    break;
                case InvoiceItemType.RegistrationFee:
                    reg += item.TotalAmount;
                    break;
                case InvoiceItemType.DiscountWaiver:
                    discount += item.TotalAmount;
                    break;
                case InvoiceItemType.LatePenalty:
                    late += item.TotalAmount;
                    break;
                default:
                    tuition += item.TotalAmount;
                    break;
            }
        }

        TotalTuition = tuition;
        TotalLabFees = lab;
        TotalRegistrationFees = reg;
        TotalDiscounts = discount;
        TotalLatePenalties = late;

        var net = (TotalTuition + TotalLabFees + TotalRegistrationFees + TotalLatePenalties) - TotalDiscounts;
        NetAmountDue = net.IsNegative ? Money.Zero(currency) : net;

        UpdatePaymentStatus();
        MarkUpdated();
    }

    public void Issue()
    {
        if (Status != InvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot issue invoice that is currently {Status}.");

        Status = InvoiceStatus.Issued;
        MarkUpdated();
    }

    public void RecordPayment(Money amount)
    {
        AmountPaid += amount;
        UpdatePaymentStatus();
        MarkUpdated();
    }

    private void UpdatePaymentStatus()
    {
        if (AmountPaid >= NetAmountDue && NetAmountDue.IsPositive)
        {
            Status = InvoiceStatus.PaidInFull;
        }
        else if (AmountPaid.IsPositive)
        {
            Status = InvoiceStatus.PartiallyPaid;
        }
        else if (!NetAmountDue.IsPositive && TotalDiscounts.IsPositive && Status == InvoiceStatus.Issued)
        {
            // Waived in full: nothing is left to pay.
            Status = InvoiceStatus.PaidInFull;
        }
    }

    public void Cancel()
    {
        Status = InvoiceStatus.Cancelled;
        MarkUpdated();
    }
}

public class InvoiceLineItem : BaseEntity
{
    public Guid StudentInvoiceId { get; private set; }
    public StudentInvoice StudentInvoice { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public Money UnitPrice { get; private set; }
    public Money TotalAmount { get; private set; }
    public InvoiceItemType ItemType { get; private set; }

    private InvoiceLineItem()
    {
        UnitPrice = Money.Zero();
        TotalAmount = Money.Zero();
    }

    public InvoiceLineItem(
        Guid studentInvoiceId,
        string description,
        int quantity,
        Money unitPrice,
        InvoiceItemType itemType)
    {
        StudentInvoiceId = studentInvoiceId;
        Description = description.Trim();
        Quantity = quantity <= 0 ? 1 : quantity;
        UnitPrice = unitPrice;
        TotalAmount = unitPrice * Quantity;
        ItemType = itemType;
    }
}
