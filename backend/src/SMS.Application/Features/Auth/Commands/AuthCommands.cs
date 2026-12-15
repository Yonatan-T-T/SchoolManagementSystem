using MediatR;
using SMS.Application.Features.Auth.DTOs;

namespace SMS.Application.Features.Auth.Commands;

public record LoginCommand(
    string Email,
    string Password,
    string? MfaCode = null,
    string? IpAddress = null,
    string? DeviceFingerprint = null) : IRequest<AuthResultDto>;

public record RefreshTokenCommand(
    string RawRefreshToken,
    string? IpAddress = null,
    string? DeviceFingerprint = null) : IRequest<AuthResultDto>;

public record RevokeTokenCommand(
    string RawRefreshToken,
    string Reason = "User logout") : IRequest<bool>;

public record SetupMfaCommand(
    Guid UserId) : IRequest<MfaSetupDto>;

public record VerifyMfaSetupCommand(
    Guid UserId,
    string Secret,
    string Code) : IRequest<bool>;

public record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest<bool>;

/// <summary>Always succeeds from the caller's view, so the endpoint cannot be used to discover which emails have accounts.</summary>
public record RequestPasswordResetCommand(string Email) : IRequest<bool>;

public record ResetPasswordCommand(string Token, string NewPassword) : IRequest<bool>;
