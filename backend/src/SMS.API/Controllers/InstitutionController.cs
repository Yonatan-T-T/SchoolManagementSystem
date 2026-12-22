using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Institution;
using SMS.Domain.Enums;

namespace SMS.API.Controllers;

/// <summary>School type (university or K-12) and school-wide settings.</summary>
[Route("api/[controller]")]
public class InstitutionController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public InstitutionController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Public: the portals read this before sign-in to choose labels ("Principal" or "Dean") and hide pages the school
    /// does not use. Contains nothing confidential.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<InstitutionProfileDto>> Profile() => Ok(await _mediator.Send(new GetInstitutionProfileQuery()));

    [HttpGet("settings")]
    [Authorize(Roles = nameof(UserRoleType.SuperAdmin))]
    public async Task<ActionResult<InstitutionSettingsDto>> Settings() => Ok(await _mediator.Send(new GetInstitutionSettingsQuery()));

    /// <summary>The school type can only change while there are no students; the other settings can change at any time.</summary>
    [HttpPut("settings")]
    [Authorize(Roles = nameof(UserRoleType.SuperAdmin))]
    public async Task<ActionResult<InstitutionSettingsDto>> UpdateSettings([FromBody] UpdateInstitutionSettingsCommand command) =>
        Ok(await _mediator.Send(command));
}
