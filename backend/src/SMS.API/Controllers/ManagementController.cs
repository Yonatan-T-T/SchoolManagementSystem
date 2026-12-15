using SMS.API.Common;
using SMS.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.ManagementPortal.Commands;
using SMS.Application.Features.ManagementPortal.DTOs;
using SMS.Application.Features.ManagementPortal.Queries;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "ManagementOnly")]
public class ManagementController : SmsControllerBase
{
    private readonly IMediator _mediator;

    public ManagementController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ExecutiveDashboardDto>> GetDashboard()
    {
        var result = await _mediator.Send(new GetExecutiveDashboardQuery());
        return Ok(result);
    }

    [HttpGet("faculty-workload")]
    public async Task<ActionResult<List<FacultyWorkloadDto>>> GetFacultyWorkload([FromQuery] Guid? departmentId)
    {
        var result = await _mediator.Send(new GetFacultyWorkloadSummaryQuery(departmentId));
        return Ok(result);
    }

    [HttpPost("sections/{courseSectionId:guid}/assign-instructor")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireDepartmentHead)]
    public async Task<ActionResult<bool>> AssignInstructor(Guid courseSectionId, [FromBody] AssignInstructorRequest request)
    {
        var command = new AssignInstructorToSectionCommand(courseSectionId, request.InstructorUserId, ActorId);
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("leave/pending")]
    public async Task<ActionResult<List<PendingApprovalSummaryDto>>> GetPendingLeaveRequests(
        [FromQuery] bool isDean = false, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultSize)
    {
        return this.OkPaged(await _mediator.Send(new GetPendingLeaveApprovalsQuery(ActorId, isDean, new PageRequest(page, pageSize))));
    }

    [HttpPost("leave/{leaveRequestId:guid}/chair-review")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireDepartmentHead)]
    public async Task<ActionResult<bool>> ChairReview(Guid leaveRequestId, [FromBody] ReviewLeaveRequest request)
    {
        var command = new ApproveFacultyLeaveByChairCommand(leaveRequestId, ActorId, request.Approved, request.Notes);
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("leave/{leaveRequestId:guid}/dean-review")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireDean)]
    public async Task<ActionResult<bool>> DeanReview(Guid leaveRequestId, [FromBody] ReviewLeaveRequest request)
    {
        var command = new ApproveFacultyLeaveByDeanCommand(leaveRequestId, ActorId, request.Approved, request.Notes);
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("students/{studentId:guid}/approve-overload")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireDean)]
    public async Task<ActionResult<bool>> ApproveOverload(Guid studentId, [FromBody] ApproveOverloadRequest request)
    {
        var command = new ApproveCourseOverloadCommand(studentId, request.SemesterId, ActorId, request.MaxCredits, request.Justification);
        var result = await _mediator.Send(command);
        return Ok(result);
    }
}

public record AssignInstructorRequest(Guid InstructorUserId);
public record ReviewLeaveRequest(bool Approved, string? Notes);
public record ApproveOverloadRequest(Guid SemesterId, int MaxCredits, string? Justification);
