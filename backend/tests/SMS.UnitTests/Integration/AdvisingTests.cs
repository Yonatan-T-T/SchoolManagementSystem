using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Advising;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Security;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class AdvisingTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private static async Task<Guid> AddFaculty(TestHarness h, string email)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var hasher = s.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var u = new User(email, hasher.HashPassword("Faculty@1234!"), "Ada", "Advisor");
        db.Users.Add(u);
        var dept = await db.Departments.FirstAsync();
        db.FacultyProfiles.Add(new FacultyProfile(u.Id, dept.Id, "Professor", "B-12"));
        await db.SaveChangesAsync();
        return u.Id;
    }

    [Fact]
    public async Task OnlyFacultyCanBeAdvisors_AndAssignmentNotifiesBothSides()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var advisor = await AddFaculty(h, "ada@test.edu");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new AssignAdvisorCommand(sc.StudentId, sc.UserId)));
        await Send(h, new AssignAdvisorCommand(sc.StudentId, advisor));

        var mine = await Send(h, new GetAdviseesQuery(advisor));
        Assert.Equal(sc.StudentId, mine.Single().StudentId);
        var info = await Send(h, new GetStudentAdvisingQuery(sc.StudentId));
        Assert.Equal(advisor, info.Advisor!.UserId);
        Assert.Equal("B-12", info.Advisor.OfficeLocation);

        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.Single(db.Notifications.Where(n => n.UserId == sc.UserId));
        Assert.Single(db.Notifications.Where(n => n.UserId == advisor));
    }

    [Fact]
    public async Task Advisor_SeesOnlyOwnAdvisees()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var advisor = await AddFaculty(h, "ada@test.edu");
        var other = await AddFaculty(h, "bob@test.edu");
        await Send(h, new AssignAdvisorCommand(sc.StudentId, advisor));

        Assert.Empty(await Send(h, new GetAdviseesQuery(other)));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new GetAdviseeDetailQuery(other, sc.StudentId)));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new AddAdvisingNoteCommand(other, sc.StudentId, "hi", true)));
        var detail = await Send(h, new GetAdviseeDetailQuery(advisor, sc.StudentId));
        Assert.Equal("BSC", detail.Audit.ProgramCode);
    }

    [Fact]
    public async Task PrivateNotes_AreHiddenFromTheStudent()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var advisor = await AddFaculty(h, "ada@test.edu");
        await Send(h, new AssignAdvisorCommand(sc.StudentId, advisor));

        await Send(h, new AddAdvisingNoteCommand(advisor, sc.StudentId, "Struggling with workload, monitor", false));
        await Send(h, new AddAdvisingNoteCommand(advisor, sc.StudentId, "Please see me about your plan", true));

        var student = await Send(h, new GetStudentAdvisingQuery(sc.StudentId));
        Assert.Equal("Please see me about your plan", student.Notes.Single().Text);
        Assert.Equal(2, (await Send(h, new GetAdviseeDetailQuery(advisor, sc.StudentId))).Notes.Count);
    }

    [Fact]
    public async Task BulkAssign_OnlyTouchesStudentsWithoutAnAdvisor()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var first = await AddFaculty(h, "ada@test.edu");
        var second = await AddFaculty(h, "bob@test.edu");
        Assert.Equal(1, await Send(h, new AssignAdvisorToProgramCommand(sc.ProgramId, first)));
        Assert.Equal(0, await Send(h, new AssignAdvisorToProgramCommand(sc.ProgramId, second)));
        Assert.Single(await Send(h, new GetAdviseesQuery(first)));
    }
}
