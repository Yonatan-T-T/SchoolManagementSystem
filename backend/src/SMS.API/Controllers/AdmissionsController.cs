using SMS.API.Common;
using SMS.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Features.Admissions;
using SMS.Application.Features.Auth.Commands;

namespace SMS.API.Controllers;

public record ApplyRequest(string FirstName, string LastName, string Email, string? PhoneNumber, DateOnly DateOfBirth,
    Guid ProgramId, string PreviousSchool, decimal? PreviousGpa, string? Statement);
public record CheckStatusRequest(string ReferenceNumber, string Email);
public record DecideRequest(string Decision, string? Note);
public record EnrollRequest(DateOnly AdmissionDate, Guid? CurrentSemesterId);
public record OpenProgramDto(Guid Id, string Code, string Name);

/// <summary>Public application intake. Anonymous, tightly rate limited, and creates no user account.</summary>
[ApiController]
[Route("api/admissions")]
public class AdmissionsController : SmsControllerBase
{
    private readonly IMediator _mediator;
    private readonly SMS.Application.Common.Interfaces.ISMSDbContext _db;

    public AdmissionsController(IMediator mediator, SMS.Application.Common.Interfaces.ISMSDbContext db)
    {
        _mediator = mediator;
        _db = db;
    }

    [AllowAnonymous]
    [HttpGet("programs")]
    public async Task<ActionResult<List<OpenProgramDto>>> Programs() =>
        Ok(await _db.Programs.AsNoTracking().OrderBy(p => p.Name).Select(p => new OpenProgramDto(p.Id, p.Code, p.Name)).ToListAsync());

    [AllowAnonymous]
    [EnableRateLimiting("public-apply")]
    [HttpPost("apply")]
    public async Task<ActionResult<ApplicationReceiptDto>> Apply([FromBody] ApplyRequest r) =>
        Ok(await _mediator.Send(new SubmitApplicationCommand(r.FirstName, r.LastName, r.Email, r.PhoneNumber, r.DateOfBirth,
            r.ProgramId, r.PreviousSchool, r.PreviousGpa, r.Statement)));

    [AllowAnonymous]
    [EnableRateLimiting("public-apply")]
    [HttpPost("status")]
    public async Task<ActionResult<ApplicationStatusDto>> Status([FromBody] CheckStatusRequest r) =>
        Ok(await _mediator.Send(new CheckApplicationStatusQuery(r.ReferenceNumber, r.Email)));

    [Authorize(Policy = "RegistrarOnly")]
    [HttpGet("applications")]
    public async Task<ActionResult<List<AdmissionApplicationDto>>> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultSize) =>
        this.OkPaged(await _mediator.Send(new ListApplicationsQuery(status, new PageRequest(page, pageSize))));

    [Authorize(Policy = "RegistrarOnly")]
    [HttpPost("applications/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, [FromBody] DecideRequest r)
    {
        await _mediator.Send(new DecideApplicationCommand(id, ActorId, r.Decision, r.Note));
        return NoContent();
    }

    [Authorize(Policy = "RegistrarOnly")]
    [HttpPost("applications/{id:guid}/enroll")]
    public async Task<IActionResult> Enroll(Guid id, [FromBody] EnrollRequest r)
    {
        var studentId = await _mediator.Send(new EnrollApplicantCommand(id, r.AdmissionDate, r.CurrentSemesterId));
        var app = (await _mediator.Send(new ListApplicationsQuery(null, null, id))).Items.First();
        await _mediator.Send(new RequestPasswordResetCommand(app.Email));
        return Ok(new { studentId });
    }
}
