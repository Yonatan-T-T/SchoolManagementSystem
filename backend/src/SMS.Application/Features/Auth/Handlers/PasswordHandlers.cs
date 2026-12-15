using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Auth.Commands;
using SMS.Domain.Entities.Security;

namespace SMS.Application.Features.Auth.Handlers;

public static class PasswordPolicy
{
    public const int MinLength = 12;
}

public class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(PasswordPolicy.MinLength).MaximumLength(128)
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must differ from the current one.");
    }
}

public class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(PasswordPolicy.MinLength).MaximumLength(128);
    }
}

internal static class PasswordTokens
{
    public static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
}

public class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, bool>
{
    private readonly ISMSDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly ICurrentUserService _current;

    public ChangePasswordCommandHandler(ISMSDbContext db, IPasswordHasher hasher, ICurrentUserService current)
    {
        _db = db;
        _hasher = hasher;
        _current = current;
    }

    public async Task<bool> Handle(ChangePasswordCommand request, CancellationToken ct)
    {
        var userId = _current.UserId ?? throw new ForbiddenAccessException("Sign in to change your password.");
        var user = await _db.Users.Include(u => u.RefreshTokens).FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new ForbiddenAccessException("Account not found.");

        if (!_hasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            throw new SMS.Application.Common.Exceptions.ValidationException(new[] { new ValidationFailure(nameof(request.CurrentPassword), "The current password is incorrect.") });

        user.UpdatePassword(_hasher.HashPassword(request.NewPassword));
        // Every other signed-in device must authenticate again with the new password.
        foreach (var t in user.RefreshTokens.Where(t => t.IsActive)) t.Revoke("Password changed");
        await _db.SaveChangesAsync(ct);
        return true;
    }
}

public class RequestPasswordResetCommandHandler : IRequestHandler<RequestPasswordResetCommand, bool>
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private readonly ISMSDbContext _db;
    private readonly IAccountMailer _mailer;

    public RequestPasswordResetCommandHandler(ISMSDbContext db, IAccountMailer mailer)
    {
        _db = db;
        _mailer = mailer;
    }

    public async Task<bool> Handle(RequestPasswordResetCommand request, CancellationToken ct)
    {
        string email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email && u.IsActive, ct);
        if (user == null) return true;

        var now = DateTime.UtcNow;
        // Only the newest link works.
        var older = await _db.PasswordResetTokens.Where(t => t.UserId == user.Id && t.UsedAtUtc == null).ToListAsync(ct);
        foreach (var t in older) t.MarkUsed(now);

        string raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        _db.PasswordResetTokens.Add(new PasswordResetToken(user.Id, PasswordTokens.Hash(raw), now.Add(Lifetime)));
        await _db.SaveChangesAsync(ct);

        await _mailer.SendPasswordResetAsync(user.Email, user.FullName, raw, ct);
        return true;
    }
}

public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, bool>
{
    private readonly ISMSDbContext _db;
    private readonly IPasswordHasher _hasher;

    public ResetPasswordCommandHandler(ISMSDbContext db, IPasswordHasher hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    public async Task<bool> Handle(ResetPasswordCommand request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        string hash = PasswordTokens.Hash(request.Token.Trim());
        var grant = await _db.PasswordResetTokens.Include(t => t.User).ThenInclude(u => u.RefreshTokens)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (grant == null || !grant.IsUsable(now) || !grant.User.IsActive)
            throw new SMS.Application.Common.Exceptions.ValidationException(new[] { new ValidationFailure(nameof(request.Token), "This reset link is invalid or has expired. Request a new one.") });

        grant.MarkUsed(now);
        grant.User.UpdatePassword(_hasher.HashPassword(request.NewPassword));
        grant.User.RegisterSuccessfulLogin(grant.User.LastLoginAtUtc ?? now); // clears the failed-attempt counter and lockout
        foreach (var t in grant.User.RefreshTokens.Where(t => t.IsActive)) t.Revoke("Password reset");
        await _db.SaveChangesAsync(ct);
        return true;
    }
}
