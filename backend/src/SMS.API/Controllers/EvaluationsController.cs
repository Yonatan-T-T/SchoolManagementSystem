using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Evaluations;

namespace SMS.API.Controllers;

/// <summary>Aggregated, anonymous results. Sections with too few responses are returned without scores or comments.</summary>
[ApiController]
[Route("api/evaluations")]
public class EvaluationsController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public EvaluationsController(IMediator mediator) => _mediator = mediator;

    /// <summary>An instructor's own sections only.</summary>
    [Authorize(Policy = "FacultyPortal")]
    [HttpGet("mine")]
    public async Task<ActionResult<List<SectionEvaluationSummaryDto>>> Mine() =>
        Ok(await _mediator.Send(new GetInstructorEvaluationsQuery(ActorId)));

    [Authorize(Policy = "EvaluationOversight")]
    [HttpGet("summary")]
    public async Task<ActionResult<List<SectionEvaluationSummaryDto>>> Summary([FromQuery] Guid? semesterId) =>
        Ok(await _mediator.Send(new GetEvaluationSummaryQuery(semesterId)));
}
