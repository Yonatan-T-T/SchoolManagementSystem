using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SMS.Application.Features.Documents;

namespace SMS.API.Controllers;

/// <summary>Public check of an official document's code (the QR on the printed page points here). Reveals no grades.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/verify")]
public class VerifyController : ControllerBase
{
    private readonly IMediator _mediator;
    public VerifyController(IMediator mediator) => _mediator = mediator;

    [EnableRateLimiting("public-apply")]
    [HttpGet("{code}")]
    public async Task<ActionResult<DocumentVerificationDto>> Verify(string code) => Ok(await _mediator.Send(new VerifyDocumentQuery(code)));
}
