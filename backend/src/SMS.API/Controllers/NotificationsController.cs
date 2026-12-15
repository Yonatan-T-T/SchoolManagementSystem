using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Notifications;

namespace SMS.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class NotificationsController : SmsControllerBase
{
    private readonly IMediator _mediator;
    public NotificationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> Mine() => Ok(await _mediator.Send(new GetMyNotificationsQuery()));

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id) => Ok(await _mediator.Send(new MarkNotificationReadCommand(id)));

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead() => Ok(await _mediator.Send(new MarkNotificationReadCommand(null)));
}
