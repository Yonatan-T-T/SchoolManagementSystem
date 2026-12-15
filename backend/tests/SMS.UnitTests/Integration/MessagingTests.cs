using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Messaging;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class MessagingTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private static async Task<Guid> AddUser(TestHarness h, string email, params UserRoleType[] roles)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var hasher = s.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var u = new User(email, hasher.HashPassword("Pass@1234567!"), email.Split('@')[0], "Test");
        db.Users.Add(u);
        foreach (var r in roles)
        {
            var role = await db.Roles.FirstOrDefaultAsync(x => x.RoleType == r);
            if (role == null) { role = new Role(r, r.ToString()); db.Roles.Add(role); await db.SaveChangesAsync(); }
            db.UserRoles.Add(new UserRole(u.Id, role.Id));
        }
        await db.SaveChangesAsync();
        return u.Id;
    }

    /// <summary>Makes a faculty member the instructor of the seeded section and enrols the seeded student in it.</summary>
    private static async Task<Guid> Teacher(TestHarness h, Scenario sc)
    {
        var id = await AddUser(h, "prof@test.edu", UserRoleType.Teacher);
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        db.FacultyProfiles.Add(new FacultyProfile(id, (await db.Departments.FirstAsync()).Id, "Professor", "B1"));
        (await db.CourseSections.FirstAsync(x => x.Id == sc.SectionId)).AssignInstructor(id);
        db.Enrollments.Add(new Enrollment(sc.StudentId, sc.SectionId, sc.SemesterId));
        await db.SaveChangesAsync();
        return id;
    }

    [Fact]
    public async Task Student_CanMessageTheirInstructor_AndTheyCanReply()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var prof = await Teacher(h, sc);

        var contacts = await Send(h, new SearchContactsQuery(sc.UserId, null));
        Assert.Contains(contacts, c => c.UserId == prof && c.Label.StartsWith("Instructor"));

        var id = await Send(h, new StartThreadCommand(sc.UserId, prof, "Question about the syllabus", "Is the midterm open book?"));
        Assert.Equal(1, await Send(h, new GetUnreadCountQuery(prof)));
        Assert.Equal(0, await Send(h, new GetUnreadCountQuery(sc.UserId)));

        var thread = await Send(h, new GetThreadQuery(prof, id));
        Assert.Single(thread.Messages);
        Assert.Equal(0, await Send(h, new GetUnreadCountQuery(prof))); // opening reads it

        await Send(h, new ReplyCommand(prof, id, "No, closed book."));
        Assert.Equal(1, await Send(h, new GetUnreadCountQuery(sc.UserId)));
        var mine = await Send(h, new GetThreadQuery(sc.UserId, id));
        Assert.Equal(2, mine.Messages.Count);
        Assert.True(mine.Messages[0].Mine);
        Assert.False(mine.Messages[1].Mine);
    }

    [Fact]
    public async Task Student_CannotStartAConversationWithStrangers_OrOtherStudents()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var stranger = await AddUser(h, "other.prof@test.edu", UserRoleType.Teacher);
        var classmate = await AddUser(h, "classmate@test.edu", UserRoleType.Student);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new StartThreadCommand(sc.UserId, stranger, "Hi", "Hello")));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new StartThreadCommand(sc.UserId, classmate, "Hi", "Hello")));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new StartThreadCommand(sc.UserId, sc.UserId, "Me", "Myself")));
    }

    [Fact]
    public async Task OfficeStaff_CanMessageAStudent_StudentCanReplyButNotStartWithThem()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var registrar = await AddUser(h, "reg@test.edu", UserRoleType.Registrar);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new StartThreadCommand(sc.UserId, registrar, "Help", "Please")));
        var id = await Send(h, new StartThreadCommand(registrar, sc.UserId, "Missing document", "Please upload your ID."));
        await Send(h, new ReplyCommand(sc.UserId, id, "Uploaded, thanks."));
        Assert.Equal(1, await Send(h, new GetUnreadCountQuery(registrar)));
    }

    [Fact]
    public async Task OnlyParticipants_CanReadOrReply()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var prof = await Teacher(h, sc);
        var outsider = await AddUser(h, "nosy@test.edu", UserRoleType.Registrar);
        var id = await Send(h, new StartThreadCommand(sc.UserId, prof, "Private", "Only us"));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new GetThreadQuery(outsider, id)));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new ReplyCommand(outsider, id, "Hi")));
        Assert.Empty(await Send(h, new ListThreadsQuery(outsider)));
    }

    [Fact]
    public async Task Guardians_CannotMessage_AndSpamIsRateLimited()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var guardian = await AddUser(h, "parent@test.edu", UserRoleType.Guardian);
        var prof = await Teacher(h, sc);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new StartThreadCommand(guardian, prof, "Hi", "Hello")));

        var id = await Send(h, new StartThreadCommand(sc.UserId, prof, "Chatty", "1"));
        for (int i = 2; i <= MessagingHandlers.MaxMessagesPerHour; i++) await Send(h, new ReplyCommand(sc.UserId, id, $"msg {i}"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ReplyCommand(sc.UserId, id, "one too many")));
    }
}
