using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Common.Security;
using SMS.Application.Features.Auth.Commands;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Persistence.Interceptors;
using SMS.Infrastructure.Security;
using SMS.Infrastructure.Services;

namespace SMS.UnitTests.Integration;

/// <summary>Regression tests for the step-1 security and stability fixes.</summary>
public class Step1HardeningTests
{
    private const string ProtectorKey = "unit-test-data-protection-key-0123456789";

    // ---------- Column encryption ----------

    [Fact]
    public async Task NationalIdAndMfaSecret_AreStoredEncrypted_AndReadBackAsPlaintext()
    {
        using var h = new TestHarness();
        Guid userId;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var user = new User("enc@test.edu", "hash", "Enc", "User", nationalId: "ET-1234567");
            user.EnableMfa("JBSWY3DPEHPK3PXP");
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }

        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var raw = await db.Database.SqlQueryRaw<string>(
                "SELECT \"NationalId\" || '|' || \"MfaSecret\" AS \"Value\" FROM \"Users\" WHERE \"Email\" = 'enc@test.edu'").SingleAsync();
            Assert.DoesNotContain("ET-1234567", raw);
            Assert.DoesNotContain("JBSWY3DPEHPK3PXP", raw);
            Assert.StartsWith("enc$", raw);

            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
            Assert.Equal("ET-1234567", user.NationalId);
            Assert.Equal("JBSWY3DPEHPK3PXP", user.MfaSecret);
        }
    }

    [Fact]
    public async Task Backfill_EncryptsValuesStoredBeforeEncryptionExisted()
    {
        using var h = new TestHarness();
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            db.Users.Add(new User("legacy@test.edu", "hash", "Legacy", "User", nationalId: "placeholder"));
            await db.SaveChangesAsync();
            // Simulate a row written by the old code: plaintext straight into the column.
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"NationalId\" = 'ET-PLAIN-99' WHERE \"Email\" = 'legacy@test.edu'");
        }

        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            Assert.Equal(1, await SensitiveColumnBackfill.RunAsync(db));
        }

        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var raw = await db.Database.SqlQueryRaw<string>("SELECT \"NationalId\" AS \"Value\" FROM \"Users\" WHERE \"Email\" = 'legacy@test.edu'").SingleAsync();
            Assert.StartsWith("enc$", raw);
            Assert.Equal("ET-PLAIN-99", (await db.Users.SingleAsync(u => u.Email == "legacy@test.edu")).NationalId);
            Assert.Equal(0, await SensitiveColumnBackfill.RunAsync(db)); // idempotent
        }
    }

    // ---------- Audit log ----------

    [Fact]
    public async Task AuditLog_NeverContainsTheMfaSecret_AndMasksNationalId()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SMSDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new AuditLogInterceptor(new FakeCurrentUser(null, null, Array.Empty<string>())))
            .Options;

        await using (var db = new SMSDbContext(options, null, new AesSensitiveDataProtector(ProtectorKey)))
        {
            db.Database.EnsureCreated();
            var user = new User("audit@test.edu", "hash", "Audit", "User", nationalId: "ET-7654321");
            db.Users.Add(user);
            await db.SaveChangesAsync();
            user.EnableMfa("JBSWY3DPEHPK3PXP");
            await db.SaveChangesAsync();
        }

        await using (var db = new SMSDbContext(options, null, new AesSensitiveDataProtector(ProtectorKey)))
        {
            var logs = await db.AuditLogs.Where(a => a.EntityName == nameof(User)).ToListAsync();
            Assert.NotEmpty(logs);
            string all = string.Join("\n", logs.Select(l => l.OldValues + l.NewValues));
            Assert.DoesNotContain("JBSWY3DPEHPK3PXP", all);
            Assert.DoesNotContain("MfaSecret", all);
            Assert.DoesNotContain("ET-7654321", all);
            Assert.Contains("NationalId", all); // the change is still recorded, as "***"
        }
    }

    // ---------- MFA ----------

    [Fact]
    public async Task MfaEnrollment_UsesServerIssuedToken_AndACodeCannotBeReplayedAtLogin()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        string manualKey;
        string code;

        using (var scope = h.NewScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var totp = scope.ServiceProvider.GetRequiredService<ITotpService>();
            var setup = await mediator.Send(new SetupMfaCommand(sc.UserId));
            manualKey = setup.ManualEntryKey;
            Assert.NotEqual(manualKey, setup.Secret); // the browser holds an opaque token, not a trusted secret

            code = totp.GenerateCurrentCode(manualKey);
            Assert.True(await mediator.Send(new VerifyMfaSetupCommand(sc.UserId, setup.Secret, code)));
        }

        // The code that just enrolled the authenticator is spent: using it again to sign in is a replay.
        using (var scope = h.NewScope())
        {
            var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "Student@1234!", code)));
            Assert.Contains("already used", ex.Message);
        }

        // With MFA on, a stolen access token cannot swap in a new authenticator.
        using (var scope = h.NewScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>().Send(new SetupMfaCommand(sc.UserId)));
        }
    }

    [Fact]
    public async Task MfaVerify_RejectsSecretsTheServerDidNotIssueForThisUser()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using var scope = h.NewScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var totp = scope.ServiceProvider.GetRequiredService<ITotpService>();

        // A raw, attacker-chosen secret (the old contract) is refused.
        string attackerSecret = totp.GenerateSecret();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            mediator.Send(new VerifyMfaSetupCommand(sc.UserId, attackerSecret, totp.GenerateCurrentCode(attackerSecret))));

        // A real token issued to someone else is refused too.
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var other = new User("other@test.edu", "hash", "Other", "User");
        db.Users.Add(other);
        await db.SaveChangesAsync();
        var othersSetup = await mediator.Send(new SetupMfaCommand(other.Id));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            mediator.Send(new VerifyMfaSetupCommand(sc.UserId, othersSetup.Secret, totp.GenerateCurrentCode(othersSetup.ManualEntryKey))));
    }

    [Fact]
    public void Teachers_MustUseMfa_StudentsAndGuardiansNeedNot()
    {
        Assert.True(MfaPolicy.IsMandatoryFor(new[] { "Teacher" }));
        Assert.False(MfaPolicy.IsMandatoryFor(new[] { "Student" }));
        Assert.False(MfaPolicy.IsMandatoryFor(new[] { "Guardian" }));
    }

    // ---------- Registration ----------

    [Fact]
    public async Task Registration_MixingSemesters_IsRefused()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        Guid closedSectionId;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var year = await db.AcademicCalendarYears.FirstAsync();
            var dept = await db.Departments.FirstAsync();
            var now = DateTime.UtcNow;
            // A past semester whose registration window closed long ago.
            var closed = new Semester(year.Id, "Spring", SemesterTerm.Spring,
                DateOnly.FromDateTime(now.AddDays(-200)), DateOnly.FromDateTime(now.AddDays(-80)),
                now.AddDays(-240), now.AddDays(-210), now.AddDays(-190), now.AddDays(-70), false);
            db.Semesters.Add(closed);
            var course = new Course(dept.Id, "CS201", "Data Structures", "DS", 3, 3, 0);
            db.Courses.Add(course);
            var section = new CourseSection(course.Id, closed.Id, "01", "R7", ScheduleDays.Friday, new TimeOnly(9, 0), new TimeOnly(10, 0), 30);
            db.CourseSections.Add(section);
            await db.SaveChangesAsync();
            closedSectionId = section.Id;
        }

        using var reg = h.NewScope();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            reg.ServiceProvider.GetRequiredService<IMediator>().Send(
                new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId, closedSectionId })));
        Assert.Contains("one semester", ex.Message);
    }

    // ---------- Currency ----------

    [Fact]
    public async Task Commands_InAnotherCurrency_AreRefused()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using var scope = h.NewScope();
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            scope.ServiceProvider.GetRequiredService<IMediator>().Send(new UploadDepositSlipCommand(
                sc.StudentId, sc.SemesterId, 500m, "USD", "BR-1001", "/storage/uploads/deposit-slips/x/slip.pdf")));
        Assert.True(ex.Errors.ContainsKey("Currency"));
        Assert.Equal("ETB", SMS.Domain.ValueObjects.Money.DefaultCurrency);
    }

    // ---------- Idempotency ----------

    [Theory]
    [InlineData("/api/student/me/register", true)]
    [InlineData("/api/student/3f2504e0-4f89-11d3-9a0c-0305e82c3301/drop", true)]
    [InlineData("/api/cashier/payments/record", true)]
    [InlineData("/api/finance/invoices/generate-semester", true)]
    [InlineData("/api/finance/waivers/apply", true)]
    [InlineData("/api/finance/refunds/process", true)]
    [InlineData("/api/student/me/waitlist", false)]
    [InlineData("/api/auth/login", false)]
    public void IdempotencyKey_IsRequiredOnTheRealMoneyAndSeatRoutes(string path, bool required) =>
        Assert.Equal(required, IdempotencyPolicy.IsKeyRequired(path));

    [Fact]
    public async Task ExpiredIdempotencyRecords_ArePurged()
    {
        using var h = new TestHarness();
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            db.IdempotencyRecords.Add(new IdempotencyRecord("old", "/api/x", "h1", 200, "{}", TimeSpan.FromHours(-1)));
            db.IdempotencyRecords.Add(new IdempotencyRecord("fresh", "/api/x", "h2", 200, "{}", TimeSpan.FromHours(1)));
            await db.SaveChangesAsync();
        }

        int removed = await IdempotencyCleanupWorker.PurgeExpiredAsync(h.Services.GetRequiredService<IServiceScopeFactory>(), DateTime.UtcNow);
        Assert.Equal(1, removed);
        using var check = h.NewScope();
        Assert.Equal("fresh", (await check.ServiceProvider.GetRequiredService<SMSDbContext>().IdempotencyRecords.SingleAsync()).Key);
    }
}
