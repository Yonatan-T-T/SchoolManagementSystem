using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Finance;
using SMS.Domain.ValueObjects;
using Xunit;

namespace SMS.UnitTests.Finance;

public class FinancialHoldAndLedgerTests
{
    [Fact]
    public void FinancialAccount_ApplyDebitAndCredit_MaintainsPrecisionLedger()
    {
        var studentId = Guid.NewGuid();
        var account = new FinancialAccount(studentId, "ACC-STU-001");

        Assert.Equal(0.00m, account.CurrentBalance.Amount);
        Assert.Equal(0.00m, account.TotalDebits.Amount);
        Assert.Equal(0.00m, account.TotalCredits.Amount);

        // Tuition invoice: $1,400.00 debit
        var invoiceDebit = new Money(1400.00m, "USD");
        account.ApplyDebit(invoiceDebit);

        Assert.Equal(1400.00m, account.CurrentBalance.Amount);
        Assert.Equal(1400.00m, account.TotalDebits.Amount);

        // Student partial payment: $600.00 credit
        var paymentCredit = new Money(600.00m, "USD");
        account.ApplyCredit(paymentCredit);

        Assert.Equal(800.00m, account.CurrentBalance.Amount);
        Assert.Equal(600.00m, account.TotalCredits.Amount);

        // Student settles remaining balance: $800.00 credit
        account.ApplyCredit(new Money(800.00m, "USD"));

        Assert.Equal(0.00m, account.CurrentBalance.Amount);
        Assert.Equal(1400.00m, account.TotalCredits.Amount);
    }

    [Fact]
    public void FinancialHold_AutoRelease_LiftsHoldImmediately()
    {
        var studentId = Guid.NewGuid();
        var hold = new FinancialHold(
            studentId,
            "Unpaid tuition past due date",
            new Money(1500.00m, "USD"),
            new Money(100.00m, "USD"),
            placedBySystem: true);

        Assert.True(hold.IsActive);
        Assert.Null(hold.AutoReleasedAtUtc);

        DateTime releaseTime = DateTime.UtcNow;
        hold.AutoRelease(releaseTime);

        Assert.False(hold.IsActive);
        Assert.Equal(releaseTime, hold.AutoReleasedAtUtc);
        Assert.NotNull(hold.ReleaseNotes);
        Assert.Contains("Automatically lifted", hold.ReleaseNotes);
    }

    [Fact]
    public void GradeRecord_Locking_PreventsDirectGradeAlteration()
    {
        var record = new GradeRecord(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        record.UpdateScores(35.0m, 50.0m);

        Assert.Equal(85.0m, record.FinalScore);
        Assert.Equal("A", record.FinalLetterGrade);
        Assert.Equal(4.00m, record.GradePoints);
        Assert.False(record.IsLocked);

        // Teacher submits to registrar -> locks grades
        record.SubmitToRegistrar();
        Assert.True(record.IsLocked);
        Assert.NotNull(record.SubmittedToRegistrarAtUtc);

        // Any subsequent direct modification must be rejected by domain rule
        Assert.Throws<InvalidOperationException>(() => record.UpdateScores(40.0m, 55.0m));
    }
}
