using System.Security;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Common.Security;
using SMS.Application.Features.Auth.Commands;
using SMS.Application.Features.Auth.DTOs;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Auth.Handlers;

public class LoginCommandHandler : IRequestHandler<LoginCommand, AuthResultDto>
{
    internal const int MaxFailedAttempts = 5;
    internal static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    internal const string InvalidCredentialsMessage = "Invalid sign-in name or password.";
    internal const string ExpiredSlipMessage = "This one-time password has expired. Ask the school office for a new sign-in slip.";

    private readonly ISMSDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITotpService _totpService;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public LoginCommandHandler(
        ISMSDbContext dbContext,
        IPasswordHasher passwordHasher,
        ITotpService totpService,
        IJwtTokenService jwtTokenService,
        SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _totpService = totpService;
        _jwtTokenService = jwtTokenService;
        _institution = institution;
    }

    public async Task<AuthResultDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        DateTime nowUtc = DateTime.UtcNow;

        // Email, a pupil's student ID or a guardian's phone number.
        var user = await SMS.Application.Features.Auth.SignInNames.FindUserAsync(_dbContext, request.Email, cancellationToken);

        if (user == null || !user.IsActive)
        {
            // Spend the same CPU time as a real verification so response time does not reveal which emails exist.
            _passwordHasher.HashPassword(request.Password);
            throw new UnauthorizedAccessException(InvalidCredentialsMessage);
        }

        if (user.IsLockedOut(nowUtc))
        {
            throw new UnauthorizedAccessException("Account temporarily locked after repeated failed sign-ins. Try again later.");
        }

        string candidate = user.MustChangePassword ? SMS.Application.Features.Auth.SignInNames.NormalizeOneTimePassword(request.Password) : request.Password;
        if (!_passwordHasher.VerifyPassword(candidate, user.PasswordHash))
        {
            user.RegisterFailedLogin(nowUtc, MaxFailedAttempts, LockoutDuration);
            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAccessException(InvalidCredentialsMessage);
        }

        // Checked only after the password, so these messages never tell a stranger which accounts exist.
        var blocked = await SMS.Application.Features.Auth.PupilSignInRule.BlockedReasonAsync(_dbContext, _institution, user, cancellationToken);
        if (blocked != null) throw new UnauthorizedAccessException(blocked);

        if (user.MustChangePassword)
        {
            if (user.TemporaryPasswordExpired(nowUtc)) throw new UnauthorizedAccessException(ExpiredSlipMessage);
            user.ClearFailedLogins();
            await _dbContext.SaveChangesAsync(cancellationToken);
            // No token: the one-time password only lets the person choose their own password.
            return new AuthResultDto(AccessToken: null, ExpiresInMinutes: 0, User: null, RequiresPasswordChange: true);
        }

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();

        // Second factor: required whenever the account has MFA enrolled.
        if (user.IsMfaEnabled && !string.IsNullOrEmpty(user.MfaSecret))
        {
            if (string.IsNullOrWhiteSpace(request.MfaCode))
            {
                // Password is correct but the second factor is still outstanding: no token is issued.
                return new AuthResultDto(AccessToken: null, ExpiresInMinutes: 0, User: null, RequiresMfa: true);
            }

            long? step = _totpService.VerifyCodeStep(user.MfaSecret, request.MfaCode);
            if (step == null)
            {
                user.RegisterFailedLogin(nowUtc, MaxFailedAttempts, LockoutDuration);
                await _dbContext.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedAccessException("Invalid 6-digit MFA verification code.");
            }

            // A code works once: someone who sees it over a shoulder or in a phishing proxy cannot reuse it.
            if (!user.TryConsumeMfaStep(step.Value))
            {
                throw new UnauthorizedAccessException("That code was already used. Wait for the next code in your authenticator app.");
            }
        }

        user.RegisterSuccessfulLogin(nowUtc);

        var (accessToken, _) = _jwtTokenService.GenerateAccessToken(user, roles);

        string rawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        _dbContext.RefreshTokens.Add(new RefreshToken(
            user.Id,
            ComputeSha256(rawRefreshToken),
            nowUtc.AddDays(_jwtTokenService.RefreshTokenLifetimeDays),
            request.IpAddress,
            request.DeviceFingerprint));

        await _dbContext.SaveChangesAsync(cancellationToken);

        var student = roles.Contains("Student")
            ? await _dbContext.Students.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == user.Id, cancellationToken)
            : null;

        return new AuthResultDto(
            AccessToken: accessToken,
            ExpiresInMinutes: _jwtTokenService.AccessTokenLifetimeMinutes,
            User: BuildProfile(user, roles, student),
            RequiresMfa: false,
            RawRefreshToken: rawRefreshToken);
    }

    internal static UserProfileDto BuildProfile(User user, IReadOnlyList<string> roles, SMS.Domain.Entities.Students.Student? student) =>
        new(
            user.Id,
            user.Email,
            user.FirstName,
            user.LastName,
            user.FullName,
            roles,
            user.IsMfaEnabled,
            student?.Id,
            student?.StudentIdNumber,
            student?.HasActiveFinancialHold ?? false,
            student?.HasActiveAcademicHold ?? false,
            MfaEnrollmentRequired: !user.IsMfaEnabled && MfaPolicy.IsMandatoryFor(roles));

    private static string ComputeSha256(string raw)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

public class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, AuthResultDto>
{
    internal const string RotationReason = "Replaced by token rotation";
    internal static readonly TimeSpan RotationGracePeriod = TimeSpan.FromSeconds(30);

    private readonly ISMSDbContext _dbContext;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public RefreshTokenCommandHandler(
        ISMSDbContext dbContext,
        IJwtTokenService jwtTokenService,
        SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
        _institution = institution;
    }

    public async Task<AuthResultDto> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RawRefreshToken))
        {
            throw new UnauthorizedAccessException("Refresh token is missing.");
        }

        string incomingHash = ComputeSha256(request.RawRefreshToken);

        var existingToken = await _dbContext.RefreshTokens
            .Include(rt => rt.User)
                .ThenInclude(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(rt => rt.TokenHash == incomingHash, cancellationToken);

        if (existingToken == null)
        {
            throw new UnauthorizedAccessException("Session invalid or expired. Please sign in again.");
        }

        // Two tabs, or a page reload in the middle of a refresh, can present the same token a moment apart. A token that
        // was rotated only seconds ago is that race, not theft: issue a fresh token instead of ending every session.
        bool isConcurrentRotation = existingToken.IsRevoked &&
            existingToken.ReasonRevoked == RotationReason &&
            existingToken.RevokedAtUtc >= DateTime.UtcNow - RotationGracePeriod;

        // --- AUTOMATIC REUSE DETECTION & TOKEN FAMILY REVOCATION ---
        if (existingToken.IsRevoked && !isConcurrentRotation)
        {
            // A previously used/rotated token is being presented! This indicates token theft.
            // Immediately revoke all remaining active tokens for this user family.
            var activeUserTokens = await _dbContext.RefreshTokens
                .Where(rt => rt.UserId == existingToken.UserId && rt.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var token in activeUserTokens)
            {
                token.Revoke($"Compromised token reuse detected at {DateTime.UtcNow:u}. Token family revoked.");
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            throw new SecurityException("Security violation: Revoked refresh token reuse detected. All user sessions have been terminated.");
        }

        if (existingToken.IsExpired)
        {
            throw new UnauthorizedAccessException("Refresh token has expired. Please log in again.");
        }

        var user = existingToken.User;
        if (!user.IsActive)
        {
            throw new UnauthorizedAccessException("User account is inactive.");
        }

        // A one-time password from the school, or a pupil below the sign-in grade (the school can raise it), ends the session too.
        if (user.MustChangePassword)
            throw new UnauthorizedAccessException("Your password was reset by the school. Sign in with the one-time password on your sign-in slip.");
        var blocked = await SMS.Application.Features.Auth.PupilSignInRule.BlockedReasonAsync(_dbContext, _institution, user, cancellationToken);
        if (blocked != null)
        {
            existingToken.Revoke("Pupil sign-in not allowed for this grade");
            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAccessException(blocked);
        }

        // --- ROTATE TOKEN ---
        string newRawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        string newHash = ComputeSha256(newRawRefreshToken);

        if (!isConcurrentRotation)
            existingToken.Revoke(RotationReason, newHash);

        _dbContext.RefreshTokens.Add(new RefreshToken(
            user.Id,
            newHash,
            DateTime.UtcNow.AddDays(_jwtTokenService.RefreshTokenLifetimeDays),
            request.IpAddress,
            request.DeviceFingerprint));

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        var (newAccessToken, _) = _jwtTokenService.GenerateAccessToken(user, roles);

        var student = roles.Contains("Student")
            ? await _dbContext.Students.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == user.Id, cancellationToken)
            : null;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthResultDto(
            AccessToken: newAccessToken,
            ExpiresInMinutes: _jwtTokenService.AccessTokenLifetimeMinutes,
            User: LoginCommandHandler.BuildProfile(user, roles, student),
            RequiresMfa: false,
            RawRefreshToken: newRawRefreshToken);
    }

    private static string ComputeSha256(string raw)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

public class RevokeTokenCommandHandler : IRequestHandler<RevokeTokenCommand, bool>
{
    private readonly ISMSDbContext _dbContext;

    public RevokeTokenCommandHandler(ISMSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> Handle(RevokeTokenCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RawRefreshToken))
            return false;

        string hash = ComputeSha256(request.RawRefreshToken);
        var token = await _dbContext.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash, cancellationToken);

        if (token != null && token.IsActive)
        {
            token.Revoke(request.Reason);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }

        return false;
    }

    private static string ComputeSha256(string raw)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

/// <summary>
/// The secret being enrolled never comes back from the browser as a trusted value: the server hands out an encrypted,
/// 15-minute enrollment token bound to the user, and only a secret recovered from that token can be switched on.
/// </summary>
internal static class MfaEnrollmentToken
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private const string Purpose = "mfa-enroll-v1";

    public static string Issue(ISensitiveDataProtector protector, Guid userId, string secret, DateTime nowUtc) =>
        protector.Protect($"{Purpose}|{userId:N}|{nowUtc.Add(Lifetime).Ticks}|{secret}");

    public static string? Redeem(ISensitiveDataProtector protector, string token, Guid userId, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(token) || !token.StartsWith("enc$", StringComparison.Ordinal)) return null;
        string payload;
        try { payload = protector.Unprotect(token); }
        catch { return null; }

        var parts = payload.Split('|');
        if (parts.Length != 4 || parts[0] != Purpose) return null;
        if (!Guid.TryParseExact(parts[1], "N", out var tokenUser) || tokenUser != userId) return null;
        if (!long.TryParse(parts[2], out var ticks) || new DateTime(ticks, DateTimeKind.Utc) < nowUtc) return null;
        return parts[3];
    }
}

public class SetupMfaCommandHandler : IRequestHandler<SetupMfaCommand, MfaSetupDto>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ITotpService _totpService;
    private readonly ISensitiveDataProtector _protector;

    public SetupMfaCommandHandler(ISMSDbContext dbContext, ITotpService totpService, ISensitiveDataProtector protector)
    {
        _dbContext = dbContext;
        _totpService = totpService;
        _protector = protector;
    }

    public async Task<MfaSetupDto> Handle(SetupMfaCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user == null)
            throw new KeyNotFoundException("User not found.");

        // Replacing a working authenticator needs more than a (possibly stolen) access token: an administrator resets it.
        if (user.IsMfaEnabled)
            throw new InvalidOperationException("Two-factor authentication is already on. To move to a new phone, ask an administrator to reset it.");

        string secret = _totpService.GenerateSecret();
        string qrUri = _totpService.GenerateQrCodeUri(user.Email ?? user.Username ?? user.FullName, secret);
        string enrollmentToken = MfaEnrollmentToken.Issue(_protector, user.Id, secret, DateTime.UtcNow);

        // Secret carries the opaque enrollment token (sent back to /mfa/verify); ManualEntryKey is what the user types into the app.
        return new MfaSetupDto(enrollmentToken, qrUri, secret);
    }
}

public class VerifyMfaSetupCommandHandler : IRequestHandler<VerifyMfaSetupCommand, bool>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ITotpService _totpService;
    private readonly ISensitiveDataProtector _protector;

    public VerifyMfaSetupCommandHandler(ISMSDbContext dbContext, ITotpService totpService, ISensitiveDataProtector protector)
    {
        _dbContext = dbContext;
        _totpService = totpService;
        _protector = protector;
    }

    public async Task<bool> Handle(VerifyMfaSetupCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user == null)
            throw new KeyNotFoundException("User not found.");

        if (user.IsMfaEnabled)
            throw new InvalidOperationException("Two-factor authentication is already on. To move to a new phone, ask an administrator to reset it.");

        string? secret = MfaEnrollmentToken.Redeem(_protector, request.Secret, user.Id, DateTime.UtcNow)
            ?? throw new ArgumentException("This setup has expired or is not valid. Start two-factor setup again.");

        long? step = _totpService.VerifyCodeStep(secret, request.Code);
        if (step == null)
            throw new ArgumentException("Invalid 6-digit TOTP verification code.");

        user.EnableMfa(secret, step);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }
}
