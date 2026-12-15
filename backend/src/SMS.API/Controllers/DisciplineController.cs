using SMS.API.Common;
using SMS.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Discipline;
using SMS.Domain.Entities.Students;

namespace SMS.API.Controllers;

public record ReportIncidentRequest(Guid StudentId, DateOnly OccurredOn, IncidentCategory Category, string Description);
public record DecideIncidentRequest(bool Dismiss, Sanction Sanction, string? Notes, DateOnly? Start, DateOnly? End);
public record DecideAppealRequest(bool Uphold, string? Notes);

/// <summary>Conduct cases. Reporters see only their own reports; the board sees all.</summary>
[ApiController]
[Route("api/discipline")]
public class DisciplineController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public DisciplineController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "DisciplineReport")]
    [HttpGet("incidents")]
    public async Task<ActionResult<List<IncidentDto>>> List([FromQuery] IncidentStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultSize) =>
        this.OkPaged(await _mediator.Send(new ListIncidentsQuery(ActorId, User.IsInRole("SuperAdmin") || User.IsInRole("Registrar") || User.IsInRole("Dean") || User.IsInRole("AcademicVP"), status, new PageRequest(page, pageSize))));

    [Authorize(Policy = "DisciplineReport")]
    [HttpGet("students")]
    public async Task<ActionResult<List<DisciplineStudentDto>>> Students([FromQuery] string? search) =>
        Ok(await _mediator.Send(new SearchDisciplineStudentsQuery(search ?? "")));

    [Authorize(Policy = "DisciplineReport")]
    [HttpPost("incidents")]
    public async Task<IActionResult> Report([FromBody] ReportIncidentRequest b) =>
        Ok(new { id = await _mediator.Send(new ReportIncidentCommand(ActorId, b.StudentId, b.OccurredOn, b.Category, b.Description)) });

    [Authorize(Policy = "DisciplineBoard")]
    [HttpPost("incidents/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, [FromBody] DecideIncidentRequest b)
    {
        await _mediator.Send(new DecideIncidentCommand(ActorId, id, b.Dismiss, b.Sanction, b.Notes, b.Start, b.End));
        return NoContent();
    }

    [Authorize(Policy = "DisciplineAppeal")]
    [HttpPost("incidents/{id:guid}/appeal-decision")]
    public async Task<IActionResult> DecideAppeal(Guid id, [FromBody] DecideAppealRequest b)
    {
        await _mediator.Send(new DecideAppealCommand(ActorId, id, b.Uphold, b.Notes));
        return NoContent();
    }
}
