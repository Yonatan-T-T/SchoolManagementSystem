using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Auth.Commands;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class AuthFlowTests
{
    [Fact]
    public async Task Login_WithSeedStylePasswordButNoDbUser_IsRejected()
    {
        // The old handler accepted hard-coded credentials without touching the database.
        using var h = new TestHarness();
        using var scope = h.NewScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            mediator.Send(new LoginCommand("dean@university.edu", "Dean123!")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            mediator.Send(new LoginCommand("margaret.hamilton@university.edu", "Dean@1234!")));
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokenAndStudentProfile()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var role = new Role(UserRoleType.Student, "Student");
        db.Roles.Add(role);
        db.Set<UserRole>().Add(new UserRole(sc.UserId, role.Id));
        await db.SaveChangesAsync();

        var result = await scope.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new LoginCommand("student@test.edu", "Student@1234!"));

        Assert.False(result.RequiresMfa);
        Assert.False(string.IsNullOrEmpty(result.AccessToken));
        Assert.Equal(sc.StudentId, result.User!.StudentId);
        Assert.False(string.IsNullOrEmpty(result.RawRefreshToken));
    }

    [Fact]
    public async Task Login_FiveWrongPasswords_LocksAccountEvenForCorrectPassword()
    {
        using var h = new TestHarness();
        await h.SeedScenarioAsync();

        for (int i = 0; i < 5; i++)
        {
            using var scope = h.NewScope();
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "wrong-password")));
        }

        using var final = h.NewScope();
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            final.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "Student@1234!")));
        Assert.Contains("locked", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_WithMfaEnrolled_RequiresCodeAndIssuesNoToken()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var totp = scope.ServiceProvider.GetRequiredService<SMS.Application.Common.Interfaces.ITotpService>();
            var user = await db.Users.FirstAsync(u => u.Id == sc.UserId);
            user.EnableMfa(totp.GenerateSecret());
            await db.SaveChangesAsync();
        }

        using var login = h.NewScope();
        var result = await login.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new LoginCommand("student@test.edu", "Student@1234!"));

        Assert.True(result.RequiresMfa);
        Assert.Null(result.AccessToken);
        Assert.Null(result.RawRefreshToken);
    }

    [Fact]
    public async Task Refresh_WithUnknownToken_IsRejected()
    {
        // The old handler minted a valid Student JWT for any garbage token.
        using var h = new TestHarness();
        using var scope = h.NewScope();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand("totally-made-up-token")));
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReuseOfOldTokenRevokesAllSessions()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        string firstRefresh;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var role = new Role(UserRoleType.Student, "Student");
            db.Roles.Add(role);
            db.Set<UserRole>().Add(new UserRole(sc.UserId, role.Id));
            await db.SaveChangesAsync();
            var login = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "Student@1234!"));
            firstRefresh = login.RawRefreshToken!;
        }

        string secondRefresh;
        using (var scope = h.NewScope())
        {
            var rotated = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(firstRefresh));
            secondRefresh = rotated.RawRefreshToken!;
            Assert.NotEqual(firstRefresh, secondRefresh);
        }

        // Move the rotation outside the concurrent-refresh grace window: a late reuse is theft.
        using (var scope = h.NewScope())
        {
            await scope.ServiceProvider.GetRequiredService<SMSDbContext>().RefreshTokens
                .Where(t => t.RevokedAtUtc != null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, DateTime.UtcNow.AddMinutes(-5)));
        }

        using (var scope = h.NewScope())
        {
            await Assert.ThrowsAnyAsync<Exception>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(firstRefresh)));
        }

        using (var scope = h.NewScope())
        {
            // Token family was revoked: the legitimately rotated token no longer works either.
            await Assert.ThrowsAnyAsync<Exception>(() =>
                scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(secondRefresh)));
        }
    }

    [Fact]
    public async Task Refresh_SameTokenTwiceWithinSeconds_IsAConcurrentRefreshNotTheft()
    {
        // Two tabs (or React StrictMode) refreshing at once must not log the user out everywhere.
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        string original;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var role = new Role(UserRoleType.Student, "Student");
            db.Roles.Add(role);
            db.Set<UserRole>().Add(new UserRole(sc.UserId, role.Id));
            await db.SaveChangesAsync();
            original = (await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "Student@1234!"))).RawRefreshToken!;
        }

        string first, second;
        using (var scope = h.NewScope())
            first = (await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(original))).RawRefreshToken!;
        using (var scope = h.NewScope())
            second = (await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(original))).RawRefreshToken!;

        Assert.NotEqual(first, second);
        // Both resulting sessions are still alive.
        using (var scope = h.NewScope())
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(first));
        using (var scope = h.NewScope())
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(second));
    }
}
