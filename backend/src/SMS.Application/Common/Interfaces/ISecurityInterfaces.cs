using System.Security.Claims;
using SMS.Domain.Entities.Security;

namespace SMS.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hashedPassword);
}

public interface ITotpService
{
    string GenerateSecret();
    string GenerateCurrentCode(string secret);
    string GenerateQrCodeUri(string email, string secret, string issuer = "UniversitySMS");
    bool VerifyCode(string secret, string code, int allowedDriftSteps = 1);
    /// <summary>Like <see cref="VerifyCode"/>, but returns the matched 30-second time-step (null if the code is wrong), for replay protection.</summary>
    long? VerifyCodeStep(string secret, string code, int allowedDriftSteps = 1);
}

public interface IJwtTokenService
{
    int AccessTokenLifetimeMinutes { get; }
    int RefreshTokenLifetimeDays { get; }
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user, IEnumerable<string> roles);
    RefreshToken GenerateRefreshToken(Guid userId, string? ipAddress, string? deviceFingerprint);
    ClaimsPrincipal? GetPrincipalFromExpiredToken(string token);
}

public interface ISensitiveDataProtector
{
    string Protect(string plainText);
    string Unprotect(string cipherText);
}

/// <summary>Sends account-security email. The raw token is only ever passed here, never logged by the application.</summary>
public interface IAccountMailer
{
    Task SendPasswordResetAsync(string toEmail, string recipientName, string rawToken, CancellationToken ct = default);
}

/// <summary>Signs and checks the facts printed on official documents (keyed HMAC; the key never leaves the server).</summary>
public interface IDocumentSigner
{
    string Sign(string payload);
    bool Verify(string payload, string signature);
}
