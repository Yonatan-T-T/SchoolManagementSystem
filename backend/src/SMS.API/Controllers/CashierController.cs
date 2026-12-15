using SMS.API.Common;
using SMS.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.FinancePortal.Commands;
using SMS.Application.Features.FinancePortal.DTOs;
using SMS.Application.Features.FinancePortal.Queries;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "CashierOnly")]
public class CashierController : SmsControllerBase
{
    private readonly IMediator _mediator;

    public CashierController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("daily-collection")]
    public async Task<ActionResult<CashierDailySummaryDto>> GetDailyCollection(
        [FromQuery] DateTime? date)
    {
        var result = await _mediator.Send(new GetCashierDailyCollectionQuery(date, ActorId));
        return Ok(result);
    }

    [HttpPost("payments/record")]
    public async Task<ActionResult<CashierPaymentReceiptDto>> RecordPayment(
        [FromBody] RecordOverTheCounterPaymentCommand command,
        [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey = null)
    {
        var effectiveCommand = command with { CashierUserId = ActorId };
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            effectiveCommand = effectiveCommand with { IdempotencyKey = idempotencyKey };

        var result = await _mediator.Send(effectiveCommand);
        return Ok(result);
    }

    [HttpGet("receipts/{paymentId:guid}")]
    public async Task<ActionResult<DigitalPaymentReceiptDetailDto>> GetReceiptById(Guid paymentId)
    {
        var result = await _mediator.Send(new GetPaymentReceiptQuery(PaymentId: paymentId));
        return Ok(result);
    }

    [HttpGet("receipts/serial/{serialNumber}")]
    public async Task<ActionResult<DigitalPaymentReceiptDetailDto>> GetReceiptBySerial(string serialNumber)
    {
        var result = await _mediator.Send(new GetPaymentReceiptQuery(SerialNumber: serialNumber));
        return Ok(result);
    }

    [HttpGet("deposit-slips/pending")]
    public async Task<ActionResult<List<PendingDepositSlipDto>>> GetPendingDepositSlips([FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultSize)
    {
        return this.OkPaged(await _mediator.Send(new GetPendingDepositSlipsQuery(new PageRequest(page, pageSize))));
    }

    [HttpPost("deposit-slips/{paymentId:guid}/verify")]
    public async Task<ActionResult<bool>> VerifyDepositSlip(Guid paymentId, [FromBody] VerifyDepositSlipRequest request)
    {
        var result = await _mediator.Send(new VerifyBankDepositSlipCommand(ActorId, paymentId, request.Approved, request.RejectionReason));
        return Ok(result);
    }
}

public record VerifyDepositSlipRequest(bool Approved, string? RejectionReason);
