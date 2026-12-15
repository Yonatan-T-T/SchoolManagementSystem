using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Guardians;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class GuardianTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private static Task<Guid> Invite(TestHarness h, Scenario sc, string email = "mum@test.edu") =>
        Send(h, new InviteGuardianCommand(sc.StudentId, sc.UserId, email, "Maya", "Parent", "Mother"));

    private static async Task<Guid> GuardianUserId(TestHarness h, string email)
    {
        using var s = h.NewScope();
        return (await s.ServiceProvider.GetRequiredService<SMSDbContext>().Users.FirstAsync(u => u.Email == email)).Id;
    }

    [Fact]
    public async Task Invite_CreatesAGuardianAccount_AndLinksTheStudent()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Invite(h, sc);

        var gid = await GuardianUserId(h, "mum@test.edu");
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var roles = await db.UserRoles.Where(ur => ur.UserId == gid).Select(ur => ur.Role.RoleType).ToListAsync();
            Assert.Equal(new[] { UserRoleType.Guardian }, roles);
            Assert.Single(db.Notifications.Where(n => n.UserId == gid));
        }

        var kids = await Send(h, new GetChildrenQuery(gid));
        Assert.Equal(sc.StudentId, kids.Single().StudentId);
        Assert.Equal("Mother", kids.Single().Relationship);
        Assert.Single(await Send(h, new GetStudentGuardiansQuery(sc.StudentId)));
    }

    [Fact]
    public async Task UnlinkedGuardian_IsForbidden_AndRevokingEndsAccess()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var linkId = await Invite(h, sc);
        var gid = await GuardianUserId(h, "mum@test.edu");

        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<ISMSDbContext>();
            await GuardianAccess.EnsureLinked(db, gid, sc.StudentId, default);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => GuardianAccess.EnsureLinked(db, Guid.NewGuid(), sc.StudentId, default));
        }

        await Send(h, new RevokeGuardianCommand(sc.StudentId, linkId));
        using var s2 = h.NewScope();
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            GuardianAccess.EnsureLinked(s2.ServiceProvider.GetRequiredService<ISMSDbContext>(), gid, sc.StudentId, default));
        Assert.Empty(await Send(h, new GetChildrenQuery(gid)));
    }

    [Fact]
    public async Task StudentOrStaffEmails_CannotBecomeGuardians_AndDuplicatesAreRefused()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invite(h, sc, "student@test.edu"));
        await Invite(h, sc);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invite(h, sc));
    }

    [Fact]
    public async Task AStudent_HasAtMostFourGuardians()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        for (int i = 0; i < 4; i++) await Invite(h, sc, $"g{i}@test.edu");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invite(h, sc, "g5@test.edu"));
    }

    [Fact]
    public async Task OneGuardian_CanFollowSeveralChildren()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Invite(h, sc);
        var gid = await GuardianUserId(h, "mum@test.edu");
        Guid sibling;
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var hasher = s.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var u = new SMS.Domain.Entities.Security.User("kid2@test.edu", hasher.HashPassword("Student@1234!"), "Kid", "Two");
            db.Users.Add(u);
            var st = new SMS.Domain.Entities.Students.Student(u.Id, "STU-K2", sc.ProgramId, DateOnly.FromDateTime(DateTime.UtcNow), sc.SemesterId);
            db.Students.Add(st);
            await db.SaveChangesAsync();
            sibling = st.Id;
        }
        await Send(h, new InviteGuardianCommand(sibling, Guid.NewGuid(), "mum@test.edu", "Maya", "Parent", "Mother"));
        Assert.Equal(2, (await Send(h, new GetChildrenQuery(gid))).Count);
    }
}
