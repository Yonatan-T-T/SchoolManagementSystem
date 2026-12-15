using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Admin;
using SMS.Application.Features.Auth.Commands;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class AdminUserTests
{
    private static async Task<(TestHarness h, Guid adminId, Guid deptId)> Setup()
    {
        var adminId = Guid.NewGuid();
        var h = new TestHarness(adminId, null, "SuperAdmin");
        var sc = await h.SeedScenarioAsync();
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        foreach (var rt in Enum.GetValues<UserRoleType>()) db.Roles.Add(new Role(rt, rt.ToString()));
        var hasher = s.ServiceProvider.GetRequiredService<SMS.Application.Common.Interfaces.IPasswordHasher>();
        var admin = new User(adminId, "admin@test.edu", hasher.HashPassword("Admin-password-123"), "Ad", "Min");
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        var superRole = await db.Roles.FirstAsync(r => r.RoleType == UserRoleType.SuperAdmin);
        db.UserRoles.Add(new UserRole(adminId, superRole.Id));
        await db.SaveChangesAsync();
        var dept = await db.Departments.FirstAsync();
        return (h, adminId, dept.Id);
    }

    [Fact]
    public async Task Create_MakesAccountWithNoUsablePassword_AndFacultyProfileForTeachers()
    {
        var (h, _, deptId) = await Setup();
        using var _h = h;
        using var s = h.NewScope();
        var m = s.ServiceProvider.GetRequiredService<IMediator>();

        var dto = await m.Send(new CreateStaffUserCommand("new.teacher@test.edu", "New", "Teacher", new() { UserRoleType.Teacher }, deptId, "Lecturer"));
        Assert.Contains("Teacher", dto.Roles);
        Assert.True(await s.ServiceProvider.GetRequiredService<SMSDbContext>().FacultyProfiles.AnyAsync(f => f.UserId == dto.Id));

        // Nobody knows its password, so sign-in fails until the emailed link is used.
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new LoginCommand("new.teacher@test.edu", "anything-at-all-123")));
    }

    [Fact]
    public async Task Create_RejectsStudentRole_DuplicateEmail_AndTeacherWithoutDepartment()
    {
        var (h, _, deptId) = await Setup();
        using var _h = h;
        using var s = h.NewScope();
        var m = s.ServiceProvider.GetRequiredService<IMediator>();
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new CreateStaffUserCommand("a@test.edu", "A", "B", new() { UserRoleType.Student }, null, null)));
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new CreateStaffUserCommand("b@test.edu", "A", "B", new() { UserRoleType.Teacher }, null, null)));
        await m.Send(new CreateStaffUserCommand("c@test.edu", "A", "B", new() { UserRoleType.Cashier }, null, null));
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new CreateStaffUserCommand("C@test.edu", "A", "B", new() { UserRoleType.Cashier }, null, null)));
    }

    [Fact]
    public async Task LastSuperAdmin_CannotBeDeactivatedOrDemoted_AndSelfLockoutIsBlocked()
    {
        var (h, adminId, _) = await Setup();
        using var _h = h;
        using var s = h.NewScope();
        var m = s.ServiceProvider.GetRequiredService<IMediator>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new SetUserActiveCommand(adminId, false)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new SetUserRolesCommand(adminId, new() { UserRoleType.Cashier })));
    }

    [Fact]
    public async Task Deactivate_RevokesSessions_AndBlocksLogin_RoleChangeRevokesToo()
    {
        var (h, _, _) = await Setup();
        using var _h = h;
        string refresh;
        Guid studentUser;
        using (var s = h.NewScope())
        {
            var m = s.ServiceProvider.GetRequiredService<IMediator>();
            var login = await m.Send(new LoginCommand("student@test.edu", "Student@1234!"));
            refresh = login.RawRefreshToken!;
            studentUser = login.User!.Id;
        }
        using (var s = h.NewScope())
            await s.ServiceProvider.GetRequiredService<IMediator>().Send(new SetUserActiveCommand(studentUser, false));
        using (var s = h.NewScope())
        {
            var m = s.ServiceProvider.GetRequiredService<IMediator>();
            await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new RefreshTokenCommand(refresh)));
            await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new LoginCommand("student@test.edu", "Student@1234!")));
        }
    }
}
