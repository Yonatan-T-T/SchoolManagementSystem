using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.Waitlist;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class WaitlistTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    /// <summary>Shrinks the section to one seat and adds two more students (returns [seeded, b, c]).</summary>
    private static async Task<(Guid[] Students, Guid[] Users)> TinySection(TestHarness h, Scenario sc)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var hasher = s.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var section = await db.CourseSections.FirstAsync(x => x.Id == sc.SectionId);
        section.UpdateSchedule(section.RoomNumber, section.ScheduleDays, section.StartTime, section.EndTime, 1);

        var ids = new List<Guid> { sc.StudentId };
        var users = new List<Guid> { sc.UserId };
        foreach (var n in new[] { "b", "c" })
        {
            var u = new User($"{n}@test.edu", hasher.HashPassword("Student@1234!"), n, "Student");
            db.Users.Add(u);
            var st = new Student(u.Id, $"STU-{n}", sc.ProgramId, DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)), sc.SemesterId);
            db.Students.Add(st);
            ids.Add(st.Id);
            users.Add(u.Id);
        }
        await db.SaveChangesAsync();
        return (ids.ToArray(), users.ToArray());
    }

    private static Task Register(TestHarness h, Guid studentId, Guid sectionId) =>
        Send(h, new RegisterCoursesCommand(studentId, new List<Guid> { sectionId }));

    [Fact]
    public async Task OpenSection_CannotBeWaitlisted_FullSectionCan()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var (st, _) = await TinySection(h, sc);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new JoinWaitlistCommand(st[1], sc.SectionId)));
        await Register(h, st[0], sc.SectionId);
        await Send(h, new JoinWaitlistCommand(st[1], sc.SectionId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new JoinWaitlistCommand(st[1], sc.SectionId)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new JoinWaitlistCommand(st[0], sc.SectionId)));
    }

    [Fact]
    public async Task Drop_OffersTheSeatToTheFirstInLine_AndHoldsItForThem()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var (st, users) = await TinySection(h, sc);
        await Register(h, st[0], sc.SectionId);
        await Send(h, new JoinWaitlistCommand(st[1], sc.SectionId));
        await Task.Delay(20);
        await Send(h, new JoinWaitlistCommand(st[2], sc.SectionId));

        Assert.Equal(2, (await Send(h, new GetStudentWaitlistQuery(st[2]))).Single().Position);

        Guid enrollmentId;
        using (var s = h.NewScope())
            enrollmentId = (await s.ServiceProvider.GetRequiredService<SMSDbContext>().Enrollments.FirstAsync(e => e.StudentId == st[0])).Id;
        await Send(h, new DropCourseCommand(st[0], enrollmentId, "changed plans"));

        var first = (await Send(h, new GetStudentWaitlistQuery(st[1]))).Single();
        Assert.Equal("Offered", first.Status);
        Assert.Equal("Waiting", (await Send(h, new GetStudentWaitlistQuery(st[2]))).Single().Status);
        using (var s = h.NewScope())
            Assert.Single(s.ServiceProvider.GetRequiredService<SMSDbContext>().Notifications.Where(n => n.UserId == users[1]));

        // The held seat is not available to someone who skipped the queue...
        await Assert.ThrowsAsync<InvalidOperationException>(() => Register(h, st[2], sc.SectionId));
        // ...but the offered student can claim it.
        await Register(h, st[1], sc.SectionId);
        Assert.Empty(await Send(h, new GetStudentWaitlistQuery(st[1])));
    }

    [Fact]
    public async Task ExpiredOffer_PassesToTheNextStudent()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var (st, _) = await TinySection(h, sc);
        await Register(h, st[0], sc.SectionId);
        await Send(h, new JoinWaitlistCommand(st[1], sc.SectionId));
        await Task.Delay(20);
        await Send(h, new JoinWaitlistCommand(st[2], sc.SectionId));
        Guid enrollmentId;
        using (var s = h.NewScope())
            enrollmentId = (await s.ServiceProvider.GetRequiredService<SMSDbContext>().Enrollments.FirstAsync(e => e.StudentId == st[0])).Id;
        await Send(h, new DropCourseCommand(st[0], enrollmentId, "changed plans"));

        // Age the first offer past its deadline.
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var offer = await db.WaitlistEntries.FirstAsync(w => w.StudentId == st[1]);
            offer.Offer(DateTime.UtcNow.AddMinutes(-1));
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, await Send(h, new ProcessWaitlistsCommand()));
        Assert.Empty(await Send(h, new GetStudentWaitlistQuery(st[1])));
        Assert.Equal("Offered", (await Send(h, new GetStudentWaitlistQuery(st[2]))).Single().Status);
    }

    [Fact]
    public async Task DecliningAnOffer_PassesTheSeatOn()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var (st, _) = await TinySection(h, sc);
        await Register(h, st[0], sc.SectionId);
        await Send(h, new JoinWaitlistCommand(st[1], sc.SectionId));
        await Task.Delay(20);
        await Send(h, new JoinWaitlistCommand(st[2], sc.SectionId));
        Guid enrollmentId;
        using (var s = h.NewScope())
            enrollmentId = (await s.ServiceProvider.GetRequiredService<SMSDbContext>().Enrollments.FirstAsync(e => e.StudentId == st[0])).Id;
        await Send(h, new DropCourseCommand(st[0], enrollmentId, "changed plans"));

        var entry = (await Send(h, new GetStudentWaitlistQuery(st[1]))).Single();
        await Send(h, new LeaveWaitlistCommand(st[1], entry.Id));
        Assert.Equal("Offered", (await Send(h, new GetStudentWaitlistQuery(st[2]))).Single().Status);
    }
}
