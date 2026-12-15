using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.OnlinePayments;
using SMS.Domain.Entities.Finance;

namespace SMS.API.Controllers;

public record SimulatedCheckoutRequest(string Action);

/// <summary>
/// The simulated Chapa/Telebirr checkout. Anonymous by design (a real hosted gateway page is too); the unguessable
/// tx_ref is the credential. Every endpoint answers 404 unless Payments:Mode is Simulated.
/// </summary>
[ApiController]
[Route("api/payments/checkout")]
[AllowAnonymous]
public class PaymentsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IPaymentGateway _gateway;
    public PaymentsController(IMediator mediator, IPaymentGateway gateway) { _mediator = mediator; _gateway = gateway; }

    [HttpGet("{txRef}")]
    public async Task<ActionResult<CheckoutDto>> Get(string txRef) =>
        _gateway.IsSimulated ? Ok(await _mediator.Send(new GetCheckoutQuery(txRef))) : NotFound();

    /// <summary>Action: "pay", "decline" or "cancel". Stands in for the gateway's webhook.</summary>
    [HttpPost("{txRef}/complete")]
    public async Task<ActionResult<OnlinePaymentDto>> Complete(string txRef, [FromBody] SimulatedCheckoutRequest b)
    {
        if (!_gateway.IsSimulated) return NotFound();
        var checkout = await _mediator.Send(new GetCheckoutQuery(txRef));
        var (outcome, reason) = b.Action?.ToLowerInvariant() switch
        {
            "pay" => (OnlinePaymentStatus.Succeeded, (string?)null),
            "decline" => (OnlinePaymentStatus.Failed, "The payer's wallet declined the payment (simulated)."),
            "cancel" => (OnlinePaymentStatus.Cancelled, "The payer cancelled at checkout."),
            _ => throw new ArgumentException("Action must be pay, decline or cancel."),
        };
        var prefix = checkout.Provider == nameof(OnlinePaymentProvider.Chapa) ? "CHP" : "TBR";
        return Ok(await _mediator.Send(new SettleOnlinePaymentCommand(txRef, outcome, $"{prefix}{Guid.NewGuid():N}"[..14].ToUpperInvariant() + "-SIM", reason)));
    }
}
