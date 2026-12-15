using Microsoft.AspNetCore.Mvc;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;

namespace SMS.API.Controllers;

/// <summary>
/// Base for staff-facing controllers. The acting user is ALWAYS the authenticated principal:
/// ids of "who did this" are never accepted from request bodies, routes or query strings.
/// </summary>
[ApiController]
public abstract class SmsControllerBase : ControllerBase
{
    private ICurrentUserService? _currentUser;

    protected ICurrentUserService CurrentUser =>
        _currentUser ??= HttpContext.RequestServices.GetRequiredService<ICurrentUserService>();

    protected Guid ActorId =>
        CurrentUser.UserId ?? throw new ForbiddenAccessException("An authenticated user is required for this action.");
}
