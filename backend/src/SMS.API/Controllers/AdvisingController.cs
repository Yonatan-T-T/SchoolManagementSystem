using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Advising;

namespace SMS.API.Controllers;

public record AddNoteRequest(string Text, bool VisibleToStudent);

/// <summary>An advisor's own advisees. Every query is scoped to the signed-in faculty member.</summary>
[ApiController]
[Route("api/advising")]
[Authorize(Policy = "FacultyPortal")]
public class AdvisingController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public AdvisingController(IMediator mediator) => _mediator = mediator;

    [HttpGet("advisees")]
    public async Task<ActionResult<List<AdviseeDto>>> Advisees() => Ok(await _mediator.Send(new GetAdviseesQuery(ActorId)));

    [HttpGet("advisees/{studentId:guid}")]
    public async Task<ActionResult<AdviseeDetailDto>> Advisee(Guid studentId) => Ok(await _mediator.Send(new GetAdviseeDetailQuery(ActorId, studentId)));

    [HttpPost("advisees/{studentId:guid}/notes")]
    public async Task<IActionResult> AddNote(Guid studentId, [FromBody] AddNoteRequest body)
    {
        var id = await _mediator.Send(new AddAdvisingNoteCommand(ActorId, studentId, body.Text, body.VisibleToStudent));
        return Ok(new { id });
    }
}
