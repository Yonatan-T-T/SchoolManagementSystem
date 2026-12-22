using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Auth.Commands;
using SMS.Application.Features.Auth.DTOs;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ISMSDbContext _dbContext;
    private readonly IJwtTokenService _jwtTokenService;

    private readonly bool _enforceMfa;

    public AuthController(IMediator mediator, ISMSDbContext dbContext, IJwtTokenService jwtTokenService, IConfiguration configuration, IHostEnvironment environment)
    {
        // Same switch the MandatoryMfaMiddleware uses: only tell the client to enrol when the API would actually block it.
        _enforceMfa = configuration.GetValue("Security:EnforceMandatoryMfa", !environment.IsDevelopment());
        _mediator = mediator;
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
    }

    private UserProfileDto WithEnforcement(UserProfileDto p) => p with { MfaEnrollmentRequired = p.MfaEnrollmentRequired && _enforceMfa };

    public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
    public record ForgotPasswordRequest(string Email);
    public record ResetPasswordRequest(string Token, string NewPassword);

    [HttpPost("change-password")]
    [Authorize]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        await _mediator.Send(new ChangePasswordCommand(request.CurrentPassword, request.NewPassword));
        Response.Cookies.Delete("refreshToken");
        return Ok(new { message = "Password changed. Sign in again on your other devices." });
    }

    [HttpPost("forgot-password")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        await _mediator.Send(new RequestPasswordResetCommand(request.Email));
        return Ok(new { message = "If that email belongs to an account, a reset link is on its way." });
    }

    [HttpPost("reset-password")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        await _mediator.Send(new ResetPasswordCommand(request.Token, request.NewPassword));
        return Ok(new { message = "Password updated. You can sign in now." });
    }

    /// <summary>First sign-in with a school sign-in slip: replaces the one-time password with the person's own.</summary>
    [HttpPost("first-sign-in")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> FirstSignIn([FromBody] CompleteFirstSignInCommand request)
    {
        await _mediator.Send(request);
        return Ok(new { message = "Your password is set. Sign in with it now." });
    }

    [HttpPost("login")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        string? ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        string? deviceFingerprint = Request.Headers["User-Agent"].ToString();

        var command = new LoginCommand(
            request.Login ?? request.Email ?? string.Empty,
            request.Password,
            request.MfaCode,
            ipAddress,
            deviceFingerprint);

        var result = await _mediator.Send(command);

        if (result.RequiresPasswordChange)
        {
            return Ok(new
            {
                requiresPasswordChange = true,
                message = "Choose your own password to finish signing in."
            });
        }

        if (result.RequiresMfa)
        {
            return Ok(new
            {
                requiresMfa = true,
                message = "Two-Factor Authentication code required."
            });
        }

        SetRefreshTokenCookie(result.RawRefreshToken!);

        return Ok(new
        {
            accessToken = result.AccessToken,
            expiresInMinutes = result.ExpiresInMinutes,
            user = WithEnforcement(result.User!)
        });
    }

    [HttpGet("refresh-token")]
    [HttpPost("refresh-token")]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken()
    {
        if (!Request.Cookies.TryGetValue("refreshToken", out string? rawRefreshToken) ||
            string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return Unauthorized(new { message = "Refresh token cookie is missing. Please log in via POST /api/auth/login first." });
        }

        string? ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        string? deviceFingerprint = Request.Headers["User-Agent"].ToString();

        var command = new RefreshTokenCommand(rawRefreshToken, ipAddress, deviceFingerprint);

        try
        {
            var result = await _mediator.Send(command);

            // Rotate cookie with newly issued refresh token
            SetRefreshTokenCookie(result.RawRefreshToken!);

            return Ok(new
            {
                accessToken = result.AccessToken,
                expiresInMinutes = result.ExpiresInMinutes,
                user = WithEnforcement(result.User!)
            });
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Clear invalid or compromised cookie
            Response.Cookies.Delete("refreshToken");
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout()
    {
        if (Request.Cookies.TryGetValue("refreshToken", out string? rawRefreshToken) &&
            !string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            await _mediator.Send(new RevokeTokenCommand(rawRefreshToken, "User explicitly logged out"));
        }

        Response.Cookies.Delete("refreshToken");
        return Ok(new { message = "Successfully logged out." });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentUser()
    {
        string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var user = await _dbContext.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null || !user.IsActive)
        {
            return Unauthorized();
        }

        var student = await _dbContext.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == user.Id);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();

        var profile = new UserProfileDto(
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
            MfaEnrollmentRequired: !user.IsMfaEnabled && SMS.Application.Common.Security.MfaPolicy.IsMandatoryFor(roles));

        return Ok(WithEnforcement(profile));
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    [ProducesResponseType(typeof(MfaSetupDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetupMfa()
    {
        string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var result = await _mediator.Send(new SetupMfaCommand(userId));
        return Ok(result);
    }

    [HttpPost("mfa/verify")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyMfa([FromBody] VerifyMfaRequest request)
    {
        string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var result = await _mediator.Send(new VerifyMfaSetupCommand(userId, request.Secret, request.Code));
        return Ok(new { success = result, message = "Two-Factor Authentication enabled successfully." });
    }

    private void SetRefreshTokenCookie(string rawRefreshToken)
    {
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = true, // Transported exclusively over HTTPS in production
            SameSite = SameSiteMode.Strict, // Mitigates CSRF
            Expires = DateTime.UtcNow.AddDays(_jwtTokenService.RefreshTokenLifetimeDays)
        };

        Response.Cookies.Append("refreshToken", rawRefreshToken, cookieOptions);
    }
}

/// <param name="Login">Email, a pupil's student ID or a guardian's phone number. <c>Email</c> is the older name for the same field.</param>
public record LoginRequest(string? Email, string Password, string? MfaCode = null, string? Login = null);
public record VerifyMfaRequest(string Secret, string Code);
