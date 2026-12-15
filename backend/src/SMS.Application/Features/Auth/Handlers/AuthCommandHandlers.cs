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
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    private readonly ISMSDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITotpService _totpService;
    private readonly IJwtTokenService _jwtTokenService;

    public LoginCommandHandler(
        ISMSDbContext dbContext,
        IPasswordHasher passwordHasher,
        ITotpService totpService,
        IJwtTokenService jwtTokenService)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _totpService = totpService;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<AuthResultDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        string email = request.Email.Trim().ToLowerInvariant();
        DateTime nowUtc = DateTime.UtcNow;

        var user = await _dbContext.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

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

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            user.RegisterFailedLogin(nowUtc, MaxFailedAttempts, LockoutDuration);
            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAccessException(InvalidCredentialsMessage);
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

            if (!_totpService.VerifyCode(user.MfaSecret, request.MfaCode))
            {
                user.RegisterFailedLogin(nowUtc, MaxFailedAttempts, LockoutDuration);
                await _dbContext.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedAccessException("Invalid 6-digit MFA verification code.");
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
    private readonly ISMSDbContext _dbContext;
    private readonly IJwtTokenService _jwtTokenService;

    public RefreshTokenCommandHandler(ISMSDbContext dbContext, IJwtTokenService jwtTokenService)
    {
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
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

        // --- AUTOMATIC REUSE DETECTION & TOKEN FAMILY REVOCATION ---
        if (existingToken.IsRevoked)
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

        // --- ROTATE TOKEN ---
        string newRawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        string newHash = ComputeSha256(newRawRefreshToken);

        existingToken.Revoke("Replaced by token rotation", newHash);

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

public class SetupMfaCommandHandler : IRequestHandler<SetupMfaCommand, MfaSetupDto>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ITotpService _totpService;

    public SetupMfaCommandHandler(ISMSDbContext dbContext, ITotpService totpService)
    {
        _dbContext = dbContext;
        _totpService = totpService;
    }

    public async Task<MfaSetupDto> Handle(SetupMfaCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user == null)
            throw new KeyNotFoundException("User not found.");

        string secret = _totpService.GenerateSecret();
        string qrUri = _totpService.GenerateQrCodeUri(user.Email, secret);

        return new MfaSetupDto(secret, qrUri, secret);
    }
}

public class VerifyMfaSetupCommandHandler : IRequestHandler<VerifyMfaSetupCommand, bool>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ITotpService _totpService;

    public VerifyMfaSetupCommandHandler(ISMSDbContext dbContext, ITotpService totpService)
    {
        _dbContext = dbContext;
        _totpService = totpService;
    }

    public async Task<bool> Handle(VerifyMfaSetupCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user == null)
            throw new KeyNotFoundException("User not found.");

        bool isValid = _totpService.VerifyCode(request.Secret, request.Code);
        if (!isValid)
            throw new ArgumentException("Invalid 6-digit TOTP verification code.");

        user.EnableMfa(request.Secret);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }
}
