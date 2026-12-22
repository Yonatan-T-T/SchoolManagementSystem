using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.SchoolAccounts;

namespace SMS.API.Controllers;

/// <summary>
/// K-12: the school office's sign-in tools: guardians, sign-in slips and password resets for pupils and guardians.
/// Replies here are never kept by the idempotency store, because a slip carries a one-time password.
/// </summary>
[ApiController]
[Route("api/school-accounts")]
[Authorize(Roles = "Registrar,SuperAdmin")]
public class SchoolAccountsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserService _currentUser;

    public SchoolAccountsController(IMediator mediator, ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    [HttpGet("classes/{classGroupId:guid}")]
    public async Task<ActionResult<ClassAccountsDto>> ClassAccounts(Guid classGroupId) =>
        Ok(await _mediator.Send(new GetClassAccountsQuery(classGroupId)));

    [HttpPost("pupils/{studentId:guid}/guardians")]
    public async Task<ActionResult<AddGuardianResultDto>> AddGuardian(Guid studentId, [FromBody] AddGuardianRequest b) =>
        Ok(await _mediator.Send(new AddGuardianCommand(studentId, b.FirstName, b.LastName, b.Relationship, b.Phone, b.Email,
            _currentUser.UserId ?? throw new SMS.Application.Common.Exceptions.ForbiddenAccessException())));

    [HttpDelete("pupils/{studentId:guid}/guardians/{linkId:guid}")]
    public async Task<IActionResult> RemoveGuardian(Guid studentId, Guid linkId)
    {
        await _mediator.Send(new RemoveGuardianCommand(studentId, linkId));
        return NoContent();
    }

    /// <summary>New sign-in slips: each carries a one-time password, shown only in this reply. Also resets a forgotten password.</summary>
    [HttpPost("slips")]
    public async Task<ActionResult<List<SignInSlipDto>>> IssueSlips([FromBody] IssueSignInSlipsCommand command)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _mediator.Send(command));
    }
}

public record AddGuardianRequest(string FirstName, string LastName, string Relationship, string? Phone, string? Email);
