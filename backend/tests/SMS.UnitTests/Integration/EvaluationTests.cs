using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Evaluations;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class EvaluationTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    /// <summary>Enrols the seeded student plus extra ones in the section; moves the semester end so the window is open (or not).</summary>
    private static async Task<List<(Guid Student, Guid Enrollment)>> Enrol(TestHarness h, Scenario sc, int students, int daysUntilEnd = 3)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var hasher = s.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var sem = await db.Semesters.FirstAsync(x => x.Id == sc.SemesterId);
        db.Entry(sem).Property(x => x.EndDate).CurrentValue = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysUntilEnd));

        var result = new List<(Guid, Guid)>();
        for (int i = 0; i < students; i++)
        {
            Guid studentId;
            if (i == 0) studentId = sc.StudentId;
            else
            {
                var u = new User($"e{i}@test.edu", hasher.HashPassword("Student@1234!"), "E", $"S{i}");
                db.Users.Add(u);
                var st = new Student(u.Id, $"STU-E{i}", sc.ProgramId, DateOnly.FromDateTime(DateTime.UtcNow), sc.SemesterId);
                db.Students.Add(st);
                studentId = st.Id;
            }
            var en = new Enrollment(studentId, sc.SectionId, sc.SemesterId);
            db.Enrollments.Add(en);
            result.Add((studentId, en.Id));
        }
        await db.SaveChangesAsync();
        return result;
    }

    private static async Task Submit(TestHarness h, (Guid Student, Guid Enrollment) e, int rating = 4, string? comment = null) =>
        await Send(h, new SubmitEvaluationCommand(e.Student, e.Enrollment, rating, rating, rating, rating, rating, comment));

    [Fact]
    public async Task OpenWindow_AllowsOneSubmissionPerEnrollment()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var e = (await Enrol(h, sc, 1)).Single();

        var pending = await Send(h, new GetPendingEvaluationsQuery(sc.StudentId));
        Assert.True(pending.Single().WindowOpen);
        Assert.False(pending.Single().Submitted);

        await Submit(h, e);
        Assert.True((await Send(h, new GetPendingEvaluationsQuery(sc.StudentId))).Single().Submitted);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Submit(h, e));
    }

    [Fact]
    public async Task ClosedWindow_AndOtherStudentsEnrollments_AreRefused()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var early = (await Enrol(h, sc, 1, daysUntilEnd: 60)).Single(); // semester ends in 60 days: window opens in 46
        Assert.False((await Send(h, new GetPendingEvaluationsQuery(sc.StudentId))).Single().WindowOpen);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Submit(h, early));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Submit(h, (Guid.NewGuid(), early.Enrollment)));
    }

    [Fact]
    public async Task ResultsStayHidden_UntilEnoughStudentsHaveResponded()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var all = await Enrol(h, sc, 6);

        for (int i = 0; i < 4; i++) await Submit(h, all[i], 5, $"comment {i}");
        var hidden = (await Send(h, new GetEvaluationSummaryQuery(null))).Single(x => x.CourseSectionId == sc.SectionId);
        Assert.False(hidden.Visible);
        Assert.Null(hidden.Overall);
        Assert.Empty(hidden.Comments);
        Assert.Equal(4, hidden.Responses);

        await Submit(h, all[4], 3, "fifth");
        var shown = (await Send(h, new GetEvaluationSummaryQuery(null))).Single(x => x.CourseSectionId == sc.SectionId);
        Assert.True(shown.Visible);
        Assert.Equal(4.6, shown.Overall);
        Assert.Equal(5, shown.Comments.Count);
    }

    [Fact]
    public async Task StoredResponses_CarryNoStudentIdentity()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var e = (await Enrol(h, sc, 1)).Single();
        await Submit(h, e, 2, "honest");

        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var props = db.Model.FindEntityType(typeof(SMS.Domain.Entities.Academics.CourseEvaluation))!.GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain(props, n => n.Contains("Student") || n.Contains("Enrollment") || n == "CreatedAtUtc");
    }

    [Fact]
    public async Task InstructorSeesOnlyTheirOwnSections()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        Assert.Empty(await Send(h, new GetInstructorEvaluationsQuery(Guid.NewGuid())));
    }
}
