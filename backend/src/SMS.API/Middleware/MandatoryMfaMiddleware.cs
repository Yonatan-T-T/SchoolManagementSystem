using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Common.Security;

namespace SMS.API.Middleware;

/// <summary>
/// Server-side enforcement of mandatory MFA. Staff in privileged roles may sign in without a second factor
/// only to enroll one: every non-/api/auth endpoint answers 403 until the access token carries isMfaEnabled=true.
/// </summary>
public class MandatoryMfaMiddleware
{
    private readonly RequestDelegate _next;
    private readonly bool _enforce;

    public MandatoryMfaMiddleware(RequestDelegate next, IConfiguration configuration, IHostEnvironment environment)
    {
        _next = next;
        // On by default everywhere except Development, where seeded demo accounts have no authenticator.
        _enforce = configuration.GetValue("Security:EnforceMandatoryMfa", !environment.IsDevelopment());
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (_enforce &&
            context.User.Identity?.IsAuthenticated == true &&
            !context.Request.Path.StartsWithSegments("/api/auth") &&
            !context.Request.Path.StartsWithSegments("/api/health"))
        {
            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            bool mfaEnabled = string.Equals(context.User.FindFirstValue("isMfaEnabled"), "true", StringComparison.OrdinalIgnoreCase);

            if (!mfaEnabled && MfaPolicy.IsMandatoryFor(roles))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "MFA Enrollment Required",
                    Detail = "Your role requires two-factor authentication. Enroll an authenticator app, then sign in again.",
                    Instance = context.Request.Path
                });
                return;
            }
        }

        await _next(context);
    }
}
