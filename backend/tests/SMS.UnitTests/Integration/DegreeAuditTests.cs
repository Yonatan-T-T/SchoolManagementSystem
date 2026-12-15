using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.DegreeAudit;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class DegreeAuditTests
{
    /// <summary>Program needs only CS101 (3 credits) at a 2.0 GPA, so the scenario is easy to reason about.</summary>
    private static async Task RequireCourse(TestHarness h, Scenario sc)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var program = await db.Programs.FirstAsync(p => p.Id == sc.ProgramId);
        program.Update("B.Sc. CS", DegreeType.Bachelor, 3, 2.0m);
        await s.ServiceProvider.GetRequiredService<IMediator>().Send(new SetProgramRequirementsCommand(sc.ProgramId, new() { sc.CourseId }));
        await db.SaveChangesAsync();
    }

    private static async Task Enroll(TestHarness h, Scenario sc, bool approvedPass)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var enrollment = new Enrollment(sc.StudentId, sc.SectionId, sc.SemesterId);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();
        if (!approvedPass) return;

        var grade = new GradeRecord(enrollment.Id, sc.StudentId, sc.SectionId);
        grade.UpdateScores(40, 50);
        grade.SubmitToRegistrar();
        grade.ApproveByRegistrar();
        db.GradeRecords.Add(grade);
        var student = await db.Students.FirstAsync(x => x.Id == sc.StudentId);
        student.UpdateGpa(3.5m, 3.5m, 3);
        await db.SaveChangesAsync();
    }

    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    [Fact]
    public async Task MissingRequiredCourse_CannotApply()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await RequireCourse(h, sc);

        var audit = await Send(h, new GetDegreeAuditQuery(sc.StudentId));
        Assert.Equal("Missing", audit.RequiredCourses.Single().Status);
        Assert.False(audit.CanApply);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ApplyForGraduationCommand(sc.StudentId, null)));
    }

    [Fact]
    public async Task InProgressCourse_IsReported_ButGpaGateBlocksApplying()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await RequireCourse(h, sc);
        await Enroll(h, sc, approvedPass: false);

        var audit = await Send(h, new GetDegreeAuditQuery(sc.StudentId));
        Assert.Equal("InProgress", audit.RequiredCourses.Single().Status);
        Assert.False(audit.RequirementsComplete);

        // GPA is 0.00 for a student with no results, so applying is refused until the GPA can be met.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ApplyForGraduationCommand(sc.StudentId, null)));
    }

    [Fact]
    public async Task CompleteStudent_AppliesAndIsConferred_ThenCannotRegister()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await RequireCourse(h, sc);
        await Enroll(h, sc, approvedPass: true);

        var audit = await Send(h, new GetDegreeAuditQuery(sc.StudentId));
        Assert.Equal("Satisfied", audit.RequiredCourses.Single().Status);
        Assert.True(audit.RequirementsComplete);

        var appId = await Send(h, new ApplyForGraduationCommand(sc.StudentId, "Ready"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ApplyForGraduationCommand(sc.StudentId, null)));

        await Send(h, new ReviewGraduationApplicationCommand(appId, Guid.NewGuid(), true, null));

        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var student = await db.Students.FirstAsync(x => x.Id == sc.StudentId);
        Assert.True(student.IsGraduated);
        Assert.False(student.CanRegisterCourses);
        Assert.Equal(GraduationApplicationStatus.Conferred, (await db.GraduationApplications.SingleAsync()).Status);
        Assert.Single(db.Notifications.Where(n => n.UserId == sc.UserId));
    }

    [Fact]
    public async Task ActiveFinancialHold_BlocksConferral()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await RequireCourse(h, sc);
        await Enroll(h, sc, approvedPass: true);
        var appId = await Send(h, new ApplyForGraduationCommand(sc.StudentId, null));

        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            (await db.Students.FirstAsync(x => x.Id == sc.StudentId)).SetFinancialHold(true);
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ReviewGraduationApplicationCommand(appId, Guid.NewGuid(), true, null)));
    }

    [Fact]
    public async Task Rejecting_RequiresAReason()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await RequireCourse(h, sc);
        await Enroll(h, sc, approvedPass: true);
        var appId = await Send(h, new ApplyForGraduationCommand(sc.StudentId, null));

        await Assert.ThrowsAnyAsync<Exception>(() => Send(h, new ReviewGraduationApplicationCommand(appId, Guid.NewGuid(), false, null)));
        await Send(h, new ReviewGraduationApplicationCommand(appId, Guid.NewGuid(), false, "Missing capstone paperwork"));
        var list = await Send(h, new ListGraduationApplicationsQuery("Rejected"));
        Assert.Single(list.Items);
    }
}
