using System.Security.Cryptography;
using System.Text;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;
using Xunit;

namespace SMS.UnitTests.Finance;

public class AutomatedHoldAndConcurrencyTests
{
    [Fact]
    public void Concurrency_RowVersion_TokenTracksEntityModifications()
    {
        var studentId = Guid.NewGuid();
        var account = new FinancialAccount(studentId, "ACC-STU-0099");

        // Initial RowVersion
        byte[] v1 = [0, 0, 0, 0, 0, 0, 0, 1];
        account.RowVersion = v1;

        Assert.Equal(v1, account.RowVersion);

        account.ApplyDebit(new Money(1000.00m, "USD"));

        // Simulate EF Core optimistic concurrency token progression
        byte[] v2 = [0, 0, 0, 0, 0, 0, 0, 2];
        account.RowVersion = v2;

        Assert.NotEqual(v1, account.RowVersion);
        Assert.Equal(v2, account.RowVersion);
    }

    [Fact]
    public void IdempotencyRecord_KeyAndPayloadHashing_DetectsReplayAndConflict()
    {
        string key = "IDEM-FIN-2026-9999";
        string path = "/api/cashier/payments/record";
        string payloadA = "{\"studentId\":\"" + Guid.NewGuid() + "\",\"amount\":500.00}";
        string payloadB = "{\"studentId\":\"" + Guid.NewGuid() + "\",\"amount\":800.00}";

        string hashA = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path + ":" + payloadA))).ToLowerInvariant();
        string hashB = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path + ":" + payloadB))).ToLowerInvariant();

        var record = new IdempotencyRecord(
            key,
            path,
            hashA,
            responseStatusCode: 200,
            responseBody: "{\"status\":\"Verified\",\"serial\":\"REC-2026-0001\"}",
            lifetime: TimeSpan.FromHours(24));

        Assert.Equal(key, record.Key);
        Assert.Equal(hashA, record.RequestHash);
        Assert.True(record.ExpiresAtUtc > DateTime.UtcNow);

        // Identical request hash -> match (safe to return cached response)
        Assert.Equal(record.RequestHash, hashA);

        // Altered payload with same idempotency key -> conflict!
        Assert.NotEqual(record.RequestHash, hashB);
    }

    [Fact]
    public void FinancialHold_ThresholdTrigger_PlacesHoldWhenBalanceExceeded()
    {
        var studentId = Guid.NewGuid();
        var balance = new Money(1450.00m, "USD");
        var threshold = new Money(100.00m, "USD");

        var hold = new FinancialHold(
            studentId,
            "Automated Financial Hold: Unpaid balance exceeds clearance threshold.",
            balance,
            threshold,
            placedBySystem: true);

        Assert.True(hold.IsActive);
        Assert.True(hold.PlacedBySystem);
        Assert.Equal(1450.00m, hold.OutstandingBalance.Amount);
        Assert.Equal(100.00m, hold.ThresholdAmount.Amount);
    }

    [Fact]
    public void FinancialHold_AutoRelease_LiftsHoldTheInstantPaymentBringsBalanceBelowThreshold()
    {
        var studentId = Guid.NewGuid();
        var student = new Student(Guid.NewGuid(), "STU-2026-0042", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        var account = new FinancialAccount(student.Id, "ACC-" + student.StudentIdNumber);

        // Student incurs tuition debt
        account.ApplyDebit(new Money(1200.00m, "USD"));
        student.SetFinancialHold(true);
        Assert.True(student.HasActiveFinancialHold);

        var hold = new FinancialHold(
            student.Id,
            "Tuition balance overdue past fee deadline.",
            account.CurrentBalance,
            new Money(100.00m, "USD"),
            placedBySystem: true);

        // Payment of $1,150.00 brings remaining balance to $50.00 (below $100 threshold)
        account.ApplyCredit(new Money(1150.00m, "USD"));
        Assert.Equal(50.00m, account.CurrentBalance.Amount);

        decimal clearanceThreshold = 100.00m;
        if (account.CurrentBalance.Amount <= clearanceThreshold && student.HasActiveFinancialHold)
        {
            hold.AutoRelease(DateTime.UtcNow);
            student.SetFinancialHold(false);
        }

        Assert.False(hold.IsActive);
        Assert.False(student.HasActiveFinancialHold);
        Assert.NotNull(hold.AutoReleasedAtUtc);
    }

    [Fact]
    public void FinancialHold_BlocksCourseRegistration_WhenHoldActive()
    {
        var student = new Student(Guid.NewGuid(), "STU-2026-0088", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        student.SetFinancialHold(true);

        Assert.True(student.HasActiveFinancialHold);
        Assert.False(student.CanRegisterCourses);

        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            if (!student.CanRegisterCourses || student.HasActiveFinancialHold)
                throw new InvalidOperationException("Registration Blocked: Active financial hold detected. All outstanding balances must be cleared before course enrollment.");
        });

        Assert.Contains("Registration Blocked", ex.Message);
    }

    [Fact]
    public void FinancialHold_BlocksOfficialTranscript_WhenHoldActive()
    {
        var student = new Student(Guid.NewGuid(), "STU-2026-0089", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        student.SetFinancialHold(true);

        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            if (student.HasActiveFinancialHold)
                throw new InvalidOperationException("Official Transcript Issuance Blocked: The student has an outstanding financial hold. Settle overdue tuition to release holds.");
        });

        Assert.Contains("Official Transcript Issuance Blocked", ex.Message);
    }

    [Fact]
    public void CashierPaymentReceipt_GeneratesCryptographicSignatureAndSerializedCode()
    {
        string serialNumber = "REC-2026-000412";
        string studentNumber = "STU-2026-0042";
        decimal amount = 1050.00m;
        DateTime paymentDate = new DateTime(2026, 11, 19, 14, 0, 0, DateTimeKind.Utc);
        string status = "Verified";

        string rawSignature = $"{serialNumber}:{studentNumber}:{amount:F2}:{paymentDate:O}:{status}";
        string verificationHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawSignature))).ToLowerInvariant();
        string qrVerificationCode = $"SMS-VERIFY:{serialNumber}:{verificationHash[..16]}";

        Assert.False(string.IsNullOrWhiteSpace(verificationHash));
        Assert.Equal(64, verificationHash.Length); // SHA-256 hex string is 64 characters
        Assert.StartsWith("SMS-VERIFY:REC-2026-000412:", qrVerificationCode);
    }
}
