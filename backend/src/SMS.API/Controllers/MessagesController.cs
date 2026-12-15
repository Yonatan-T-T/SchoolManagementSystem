using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Messaging;

namespace SMS.API.Controllers;

public record StartThreadRequest(Guid RecipientUserId, string Subject, string Body);
public record ReplyRequest(string Body);

/// <summary>One-to-one messages. The signed-in user is always taken from the token.</summary>
[ApiController]
[Route("api/messages")]
[Authorize(Policy = "Messaging")]
public class MessagesController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public MessagesController(IMediator mediator) => _mediator = mediator;

    [HttpGet("threads")]
    public async Task<ActionResult<List<ThreadSummaryDto>>> Threads() => Ok(await _mediator.Send(new ListThreadsQuery(ActorId)));

    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> Unread() => Ok(await _mediator.Send(new GetUnreadCountQuery(ActorId)));

    [HttpGet("threads/{id:guid}")]
    public async Task<ActionResult<ThreadDto>> Thread(Guid id) => Ok(await _mediator.Send(new GetThreadQuery(ActorId, id)));

    [HttpGet("contacts")]
    public async Task<ActionResult<List<ContactDto>>> Contacts([FromQuery] string? search) => Ok(await _mediator.Send(new SearchContactsQuery(ActorId, search)));

    [HttpPost("threads")]
    public async Task<IActionResult> Start([FromBody] StartThreadRequest b)
    {
        var id = await _mediator.Send(new StartThreadCommand(ActorId, b.RecipientUserId, b.Subject, b.Body));
        return Ok(new { id });
    }

    [HttpPost("threads/{id:guid}/reply")]
    public async Task<IActionResult> Reply(Guid id, [FromBody] ReplyRequest b)
    {
        await _mediator.Send(new ReplyCommand(ActorId, id, b.Body));
        return NoContent();
    }
}
