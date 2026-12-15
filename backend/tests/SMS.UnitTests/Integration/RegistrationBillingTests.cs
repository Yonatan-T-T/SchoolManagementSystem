using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.ManagementPortal.Commands;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class RegistrationBillingTests
{
    [Fact]
    public async Task Register_BillsExactlyOnce_AtTheConfiguredFeeStructureRate()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(perCreditRate: 400m);

        using (var scope = h.NewScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));

            Assert.True(result.Success);
            Assert.Equal(3 * 400m, result.EstimatedTuitionImpact); // not the old hardcoded 350
        }

        using var verify = h.NewScope();
        var db = verify.ServiceProvider.GetRequiredService<SMSDbContext>();
        var invoice = await db.StudentInvoices.Include(i => i.LineItems).SingleAsync(i => i.StudentId == sc.StudentId);
        var tuitionLines = invoice.LineItems.Where(l => l.ItemType == InvoiceItemType.TuitionCredit).ToList();

        Assert.Single(tuitionLines);
        Assert.Equal(400m, tuitionLines[0].UnitPrice.Amount);
        Assert.Equal(1200m, invoice.LineItems.Sum(l => l.TotalAmount.Amount));

        var ledger = await db.FinancialLedgerEntries.ToListAsync();
        Assert.Single(ledger);
        Assert.Equal(1200m, ledger[0].DebitAmount);
    }

    [Fact]
    public async Task Register_WithoutFeeStructure_FailsAndEnrollsNothing()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(withFeeStructure: false);

        using (var scope = h.NewScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>()
                    .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId })));
        }

        using var verify = h.NewScope();
        var db = verify.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.Empty(await db.Enrollments.ToListAsync());
        Assert.Equal(0, (await db.CourseSections.SingleAsync(s => s.Id == sc.SectionId)).CurrentEnrollment);
    }

    [Fact]
    public async Task Drop_ReversesTuitionExactlyOnce()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(perCreditRate: 400m);

        using (var scope = h.NewScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));
        }

        Guid enrollmentId;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            enrollmentId = (await db.Enrollments.SingleAsync()).Id;
            var result = await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new DropCourseCommand(sc.StudentId, enrollmentId, "changed my mind"));
            Assert.Equal(-1200m, result.EstimatedTuitionImpact);
        }

        using var verify = h.NewScope();
        var vdb = verify.ServiceProvider.GetRequiredService<SMSDbContext>();
        var account = await vdb.FinancialAccounts.SingleAsync(a => a.StudentId == sc.StudentId);
        Assert.Equal(0m, account.CurrentBalance.Amount);

        var ledger = await vdb.FinancialLedgerEntries.OrderBy(e => e.CreatedAtUtc).ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.Equal(1200m, ledger.Sum(e => e.DebitAmount));
        Assert.Equal(1200m, ledger.Sum(e => e.CreditAmount));

        var invoice = await vdb.StudentInvoices.Include(i => i.LineItems).SingleAsync();
        Assert.Equal(0m, invoice.NetAmountDue.Amount);
        Assert.Single(invoice.LineItems, l => l.ItemType == InvoiceItemType.DiscountWaiver); // reversed once, not twice
        Assert.Equal(0, (await vdb.CourseSections.SingleAsync(s => s.Id == sc.SectionId)).CurrentEnrollment);
    }

    [Fact]
    public async Task Register_SameCourseTwice_IsRejected()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        using (var scope = h.NewScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));
        }

        using var again = h.NewScope();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            again.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId })));
        Assert.Contains("Already enrolled", ex.Message);
    }

    [Fact]
    public async Task Register_AboveStandardCap_NeedsApprovedOverload_ThenSucceeds()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        // Standard cap is 18 credits for a 3.2 GPA; two 10-credit courses (20) exceed it.
        Guid big1, big2;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var dept = await db.Departments.FirstAsync();
            var c1 = new Course(dept.Id, "BIG1", "Big 1", "x", 10, 3, 0);
            var c2 = new Course(dept.Id, "BIG2", "Big 2", "x", 10, 3, 0);
            db.Courses.AddRange(c1, c2);
            var s1 = new CourseSection(c1.Id, sc.SemesterId, "01", "R9", ScheduleDays.Wednesday, new TimeOnly(9, 0), new TimeOnly(10, 0), 30);
            var s2 = new CourseSection(c2.Id, sc.SemesterId, "01", "R9", ScheduleDays.Thursday, new TimeOnly(9, 0), new TimeOnly(10, 0), 30);
            db.CourseSections.AddRange(s1, s2);
            (await db.Students.FirstAsync()).UpdateGpa(3.2m, 3.2m, 60); // overload needs >= 3.00
            await db.SaveChangesAsync();
            big1 = s1.Id; big2 = s2.Id;
        }

        using (var scope = h.NewScope())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>()
                    .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { big1, big2 })));
            Assert.Contains("Credit load limit", ex.Message);
        }

        using (var scope = h.NewScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new ApproveCourseOverloadCommand(sc.StudentId, sc.SemesterId, Guid.NewGuid(), 20, "capstone"));
        }

        using (var scope = h.NewScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { big1, big2 }));
            Assert.True(result.Success);
            Assert.Equal(20, result.TotalCreditsRegistered);
        }
    }

    [Fact]
    public async Task Register_SuspendedStudent_IsBlocked()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            (await db.Students.FirstAsync()).SetAcademicStanding(AcademicStanding.Suspended);
            await db.SaveChangesAsync();
        }

        using var s = h.NewScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            s.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId })));
    }

    [Fact]
    public async Task Register_ForAnotherStudent_IsForbidden()
    {
        var attacker = Guid.NewGuid();
        using var h = new TestHarness(currentUserId: Guid.NewGuid(), currentStudentId: attacker, roles: "Student");
        var sc = await h.SeedScenarioAsync();

        using var s = h.NewScope();
        await Assert.ThrowsAsync<SMS.Application.Common.Exceptions.ForbiddenAccessException>(() =>
            s.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId })));
    }
}
