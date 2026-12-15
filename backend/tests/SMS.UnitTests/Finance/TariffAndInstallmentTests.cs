using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;
using Xunit;

namespace SMS.UnitTests.Finance;

public class TariffAndInstallmentTests
{
    [Fact]
    public void FeeStructure_CalculatesProgramTuitionAndFees_Correctly()
    {
        var programId = Guid.NewGuid();
        var calendarYearId = Guid.NewGuid();
        var perCredit = new Money(350.00m, "USD");
        var regFee = new Money(50.00m, "USD");
        var labRate = new Money(150.00m, "USD");

        var feeStructure = new FeeStructure(programId, calendarYearId, perCredit, regFee, labRate, latePenaltyPercentage: 5.0m);

        Assert.Equal(350.00m, feeStructure.PerCreditRate.Amount);
        Assert.Equal(50.00m, feeStructure.RegistrationFee.Amount);
        Assert.Equal(150.00m, feeStructure.LabFeeRate.Amount);
        Assert.Equal(5.0m, feeStructure.LatePenaltyPercentage);

        // Update fee tariff tier
        feeStructure.Update(new Money(380.00m, "USD"), new Money(60.00m, "USD"), new Money(160.00m, "USD"), 6.0m);
        Assert.Equal(380.00m, feeStructure.PerCreditRate.Amount);
        Assert.Equal(60.00m, feeStructure.RegistrationFee.Amount);
        Assert.Equal(160.00m, feeStructure.LabFeeRate.Amount);
        Assert.Equal(6.0m, feeStructure.LatePenaltyPercentage);
    }

    [Fact]
    public void InstallmentPlan_ThreePartSchedule_SplitsInvoicePrecisionCorrectly()
    {
        var yearId = Guid.NewGuid();
        var plan = new InstallmentPlan("Standard Fall Installment Plan", yearId, totalInstallments: 3, downPaymentPercentage: 40.0m);

        plan.AddRule(1, 40.0m, dueDaysFromSemesterStart: 0);   // Down payment (40%) at registration
        plan.AddRule(2, 30.0m, dueDaysFromSemesterStart: 45);  // Midterm installment (30%)
        plan.AddRule(3, 30.0m, dueDaysFromSemesterStart: 90);  // Final installment (30%)

        Assert.Equal(3, plan.Rules.Count);

        // Generate invoice with 12 credits @ $350 = $4,200 + $50 reg fee = $4,250 net
        var invoice = new StudentInvoice(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "INV-2026-0010",
            new DateOnly(2026, 9, 1));

        invoice.AddLineItem("Tuition Charge (12 credits)", 12, new Money(350.00m), InvoiceItemType.TuitionCredit);
        invoice.AddLineItem("Registration Fee", 1, new Money(50.00m), InvoiceItemType.RegistrationFee);

        Assert.Equal(4250.00m, invoice.NetAmountDue.Amount);

        // Populate installments from plan
        var semesterStart = new DateOnly(2026, 9, 1);
        foreach (var rule in plan.Rules)
        {
            var dueDate = semesterStart.AddDays(rule.DueDaysFromSemesterStart);
            var installmentAmount = invoice.NetAmountDue * (rule.PercentageOfTotal / 100.0m);
            invoice.Installments.Add(new InvoiceInstallment(invoice.Id, rule.InstallmentNumber, dueDate, installmentAmount));
        }

        Assert.Equal(3, invoice.Installments.Count);

        var first = invoice.Installments.ElementAt(0);
        Assert.Equal(1, first.InstallmentNumber);
        Assert.Equal(1700.00m, first.AmountDue.Amount); // 40% of 4250 = 1700
        Assert.Equal(new DateOnly(2026, 9, 1), first.DueDate);
        Assert.Equal(InstallmentStatus.Pending, first.Status);

        var second = invoice.Installments.ElementAt(1);
        Assert.Equal(2, second.InstallmentNumber);
        Assert.Equal(1275.00m, second.AmountDue.Amount); // 30% of 4250 = 1275
        Assert.Equal(new DateOnly(2026, 10, 16), second.DueDate);

        var third = invoice.Installments.ElementAt(2);
        Assert.Equal(3, third.InstallmentNumber);
        Assert.Equal(1275.00m, third.AmountDue.Amount); // 30% of 4250 = 1275
        Assert.Equal(new DateOnly(2026, 11, 30), third.DueDate);

        // Sum of installments equals NetAmountDue
        decimal totalInstallments = invoice.Installments.Sum(i => i.AmountDue.Amount);
        Assert.Equal(invoice.NetAmountDue.Amount, totalInstallments);
    }

    [Fact]
    public void InvoiceInstallment_PaymentTransitions_UpdatesStatusCorrectly()
    {
        var installment = new InvoiceInstallment(
            Guid.NewGuid(),
            1,
            new DateOnly(2026, 9, 15),
            new Money(1200.00m, "USD"));

        Assert.Equal(InstallmentStatus.Pending, installment.Status);

        // Partial payment: $500
        installment.RecordPayment(new Money(500.00m, "USD"));
        Assert.Equal(500.00m, installment.AmountPaid.Amount);
        Assert.Equal(InstallmentStatus.PartiallyPaid, installment.Status);

        // Remaining payment: $700
        installment.RecordPayment(new Money(700.00m, "USD"));
        Assert.Equal(1200.00m, installment.AmountPaid.Amount);
        Assert.Equal(InstallmentStatus.PaidInFull, installment.Status);
    }

    [Fact]
    public void SponsorBilling_CoverageAndBalances_TracksSponsorCommitment()
    {
        var studentId = Guid.NewGuid();
        var semesterId = Guid.NewGuid();
        var sponsor = new SponsorBilling(
            "State Department of Higher Education",
            "sponsors@state.gov",
            SponsorType.Government,
            studentId,
            semesterId,
            coveragePercentage: 75.0m,
            maxCoverageAmount: new Money(5000.00m, "USD"));

        Assert.Equal(75.0m, sponsor.CoveragePercentage);
        Assert.Equal(5000.00m, sponsor.MaxCoverageAmount.Amount);
        Assert.Equal(0.00m, sponsor.BilledAmount.Amount);
        Assert.Equal(0.00m, sponsor.PaidAmount.Amount);

        // Sponsor billed $3,000
        sponsor.RecordSponsorInvoice(new Money(3000.00m, "USD"));
        Assert.Equal(3000.00m, sponsor.BilledAmount.Amount);

        // Sponsor pays $3,000
        sponsor.RecordSponsorPayment(new Money(3000.00m, "USD"));
        Assert.Equal(3000.00m, sponsor.PaidAmount.Amount);
    }

    [Fact]
    public void StudentInvoice_AddAdjustmentCredit_ReducesNetAmountDuePrecisely()
    {
        var invoice = new StudentInvoice(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "INV-2026-0042",
            new DateOnly(2026, 10, 15));

        invoice.AddLineItem("Tuition Charge (3 courses / 9 credits)", 9, new Money(350.00m), InvoiceItemType.TuitionCredit);
        Assert.Equal(3150.00m, invoice.NetAmountDue.Amount);

        // Student drops a 3-credit course -> issue adjustment credit of $1,050
        invoice.AddAdjustmentCredit("Tuition Reversal: Dropped CS301 (3 credit hours)", new Money(1050.00m));

        Assert.Equal(3150.00m, invoice.TotalTuition.Amount);
        Assert.Equal(1050.00m, invoice.TotalDiscounts.Amount);
        Assert.Equal(2100.00m, invoice.NetAmountDue.Amount);
    }
}
