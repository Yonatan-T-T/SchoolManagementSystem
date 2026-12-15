using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Services;

/// <summary>
/// Sends account email over SMTP (Email:Host/Port/User/Password/From/EnableSsl). Without Email:Host nothing is sent:
/// the link is logged only in Development; elsewhere only the fact that mail is unconfigured is logged.
/// </summary>
public class AccountMailer : IAccountMailer
{
    private readonly IConfiguration _config;
    private readonly IHostEnvironment _env;
    private readonly ILogger<AccountMailer> _log;

    public AccountMailer(IConfiguration config, IHostEnvironment env, ILogger<AccountMailer> log)
    {
        _config = config;
        _env = env;
        _log = log;
    }

    public async Task SendPasswordResetAsync(string toEmail, string recipientName, string rawToken, CancellationToken ct = default)
    {
        string baseUrl = (_config["App:PasswordResetUrl"] ?? "http://localhost:3000").TrimEnd('/');
        string link = $"{baseUrl}/?reset={Uri.EscapeDataString(rawToken)}";
        string body = $"Hello {recipientName},\n\nUse this link to choose a new password. It works once and expires in 30 minutes:\n{link}\n\nIf you did not ask for this, ignore this email; your password is unchanged.";

        string? host = _config["Email:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            if (_env.IsDevelopment()) _log.LogWarning("Email:Host not set. Password reset link for {Email}: {Link}", toEmail, link);
            else _log.LogError("Password reset requested but Email:Host is not configured; no email was sent.");
            return;
        }

        using var client = new SmtpClient(host, _config.GetValue("Email:Port", 587))
        {
            EnableSsl = _config.GetValue("Email:EnableSsl", true),
            Credentials = string.IsNullOrEmpty(_config["Email:User"]) ? null : new NetworkCredential(_config["Email:User"], _config["Email:Password"])
        };
        using var message = new MailMessage(_config["Email:From"] ?? "no-reply@localhost", toEmail, "Reset your password", body);
        try
        {
            await client.SendMailAsync(message, ct);
        }
        catch (Exception ex)
        {
            // The caller must not learn whether the address exists, so a delivery failure is logged, not surfaced.
            _log.LogError(ex, "Failed to send password reset email.");
        }
    }
}
