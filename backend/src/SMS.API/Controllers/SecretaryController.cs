using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Application.Features.RegistrarPortal.Queries;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = SMS.Application.Common.Security.Policies.RequireSecretary)]
public class SecretaryController : ControllerBase
{
    private readonly IMediator _mediator;

    public SecretaryController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("students/{studentId:guid}/verification-letter")]
    public async Task<ActionResult<EnrollmentVerificationLetterDto>> GetVerificationLetter(Guid studentId)
    {
        var result = await _mediator.Send(new IssueEnrollmentVerificationLetterQuery(studentId));
        return Ok(result);
    }
}
