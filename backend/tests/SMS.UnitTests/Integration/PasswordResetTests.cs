using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Auth.Commands;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class PasswordResetTests
{
    private sealed class CapturingMailer : IAccountMailer
    {
        public string? Token;
        public Task SendPasswordResetAsync(string toEmail, string recipientName, string rawToken, CancellationToken ct = default)
        {
            Token = rawToken;
            return Task.CompletedTask;
        }
    }

    private static (TestHarness h, CapturingMailer mailer) Create()
    {
        var mailer = new CapturingMailer();
        var h = new TestHarness(s => s.AddSingleton<IAccountMailer>(mailer));
        return (h, mailer);
    }

    [Fact]
    public async Task Reset_WorksOnce_ChangesPassword_AndRevokesSessions()
    {
        var (h, mailer) = Create();
        using var _ = h;
        await h.SeedScenarioAsync();

        string refresh;
        using (var s = h.NewScope())
            refresh = (await s.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "Student@1234!"))).RawRefreshToken!;

        using (var s = h.NewScope())
            Assert.True(await s.ServiceProvider.GetRequiredService<IMediator>().Send(new RequestPasswordResetCommand("student@test.edu")));
        Assert.NotNull(mailer.Token);

        using (var s = h.NewScope())
            await s.ServiceProvider.GetRequiredService<IMediator>().Send(new ResetPasswordCommand(mailer.Token!, "A-much-longer-new-passphrase"));

        using (var s = h.NewScope())
            await Assert.ThrowsAnyAsync<Exception>(() => s.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(refresh)));

        using (var s = h.NewScope())
        {
            var ok = await s.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "A-much-longer-new-passphrase"));
            Assert.NotNull(ok.AccessToken);
        }

        // The link is single-use.
        using (var s = h.NewScope())
            await Assert.ThrowsAnyAsync<Exception>(() => s.ServiceProvider.GetRequiredService<IMediator>().Send(new ResetPasswordCommand(mailer.Token!, "Another-long-passphrase-1")));
    }

    [Fact]
    public async Task Reset_ForUnknownEmail_SendsNothingAndStillSucceeds()
    {
        var (h, mailer) = Create();
        using var _ = h;
        await h.SeedScenarioAsync();
        using var s = h.NewScope();
        Assert.True(await s.ServiceProvider.GetRequiredService<IMediator>().Send(new RequestPasswordResetCommand("nobody@test.edu")));
        Assert.Null(mailer.Token);
    }

    [Fact]
    public async Task Reset_RejectsShortPasswords()
    {
        var (h, mailer) = Create();
        using var _ = h;
        await h.SeedScenarioAsync();
        using (var s = h.NewScope())
            await s.ServiceProvider.GetRequiredService<IMediator>().Send(new RequestPasswordResetCommand("student@test.edu"));
        using var s2 = h.NewScope();
        await Assert.ThrowsAnyAsync<Exception>(() => s2.ServiceProvider.GetRequiredService<IMediator>().Send(new ResetPasswordCommand(mailer.Token!, "short")));
    }
}
