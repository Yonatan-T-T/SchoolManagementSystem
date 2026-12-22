namespace SMS.Application.Features.Auth.DTOs;

public record UserProfileDto(
    Guid Id,
    string? Email,
    string FirstName,
    string LastName,
    string FullName,
    IReadOnlyList<string> Roles,
    bool IsMfaEnabled,
    Guid? StudentId,
    string? StudentIdNumber,
    bool HasActiveFinancialHold,
    bool HasActiveAcademicHold,
    bool MfaEnrollmentRequired = false);

public record AuthResultDto(
    string? AccessToken,
    int ExpiresInMinutes,
    UserProfileDto? User,
    bool RequiresMfa = false,
    string? MfaSessionToken = null,
    string? RawRefreshToken = null,
    // The password was a one-time password from the school: no token until the person chooses their own (CompleteFirstSignInCommand).
    bool RequiresPasswordChange = false);

public record MfaSetupDto(
    string Secret,
    string QrCodeUri,
    string ManualEntryKey);
