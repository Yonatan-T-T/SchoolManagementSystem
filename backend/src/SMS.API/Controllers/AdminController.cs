using SMS.API.Common;
using SMS.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Admin;
using SMS.Domain.Enums;

namespace SMS.API.Controllers;

[Route("api/[controller]")]
[Authorize(Roles = nameof(UserRoleType.SuperAdmin))]
public class AdminController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public AdminController(IMediator mediator) => _mediator = mediator;

    public record CreateUserRequest(string Email, string FirstName, string LastName, List<UserRoleType> Roles, Guid? DepartmentId, string? Title);
    public record SetRolesRequest(List<UserRoleType> Roles);

    [HttpGet("users")]
    public async Task<ActionResult<List<AdminUserDto>>> Users([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultSize) =>
        this.OkPaged(await _mediator.Send(new ListUsersQuery(search, new PageRequest(page, pageSize))));

    [HttpGet("departments")]
    public async Task<ActionResult<List<DepartmentOptionDto>>> Departments() => Ok(await _mediator.Send(new ListDepartmentsQuery()));

    [HttpPost("users")]
    public async Task<ActionResult<AdminUserDto>> Create([FromBody] CreateUserRequest r) =>
        Ok(await _mediator.Send(new CreateStaffUserCommand(r.Email, r.FirstName, r.LastName, r.Roles, r.DepartmentId, r.Title)));

    [HttpPut("users/{id:guid}/roles")]
    public async Task<ActionResult<AdminUserDto>> SetRoles(Guid id, [FromBody] SetRolesRequest r) => Ok(await _mediator.Send(new SetUserRolesCommand(id, r.Roles)));

    [HttpPost("users/{id:guid}/deactivate")]
    public async Task<ActionResult<AdminUserDto>> Deactivate(Guid id) => Ok(await _mediator.Send(new SetUserActiveCommand(id, false)));

    [HttpPost("users/{id:guid}/activate")]
    public async Task<ActionResult<AdminUserDto>> Activate(Guid id) => Ok(await _mediator.Send(new SetUserActiveCommand(id, true)));

    [HttpPost("users/{id:guid}/unlock")]
    public async Task<ActionResult<AdminUserDto>> Unlock(Guid id) => Ok(await _mediator.Send(new UnlockUserCommand(id)));

    [HttpPost("users/{id:guid}/reset-mfa")]
    public async Task<ActionResult<AdminUserDto>> ResetMfa(Guid id) => Ok(await _mediator.Send(new ResetUserMfaCommand(id)));
}
