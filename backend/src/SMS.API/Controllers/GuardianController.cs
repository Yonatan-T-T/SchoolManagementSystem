using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Guardians;
using SMS.Application.Features.StudentPortal.Queries;

namespace SMS.API.Controllers;

/// <summary>Read-only views for parents and guardians. Every child route first proves an active link to that student.</summary>
[ApiController]
[Route("api/guardian")]
[Authorize(Policy = "GuardianOnly")]
public class GuardianController : SmsControllerBase
{
    private readonly IMediator _mediator;
    private readonly ISMSDbContext _db;

    public GuardianController(IMediator mediator, ISMSDbContext db)
    {
        _mediator = mediator;
        _db = db;
    }

    private async Task<Guid> Linked(Guid studentId)
    {
        await GuardianAccess.EnsureLinked(_db, ActorId, studentId, HttpContext.RequestAborted);
        return studentId;
    }

    [HttpGet("children")]
    public async Task<ActionResult<List<ChildDto>>> Children() => Ok(await _mediator.Send(new GetChildrenQuery(ActorId)));

    [HttpGet("children/{studentId:guid}/grades")]
    public async Task<IActionResult> Grades(Guid studentId) => Ok(await _mediator.Send(new GetStudentGradesQuery(await Linked(studentId))));

    [HttpGet("children/{studentId:guid}/enrollments")]
    public async Task<IActionResult> Enrollments(Guid studentId) => Ok(await _mediator.Send(new GetStudentEnrollmentsQuery(await Linked(studentId), null)));

    [HttpGet("children/{studentId:guid}/invoices")]
    public async Task<IActionResult> Invoices(Guid studentId) => Ok(await _mediator.Send(new GetStudentInvoicesQuery(await Linked(studentId))));

    [HttpGet("children/{studentId:guid}/attendance")]
    public async Task<IActionResult> Attendance(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Attendance.GetStudentAttendanceQuery(await Linked(studentId))));

    [HttpGet("children/{studentId:guid}/class")]
    public async Task<ActionResult<SMS.Application.Features.Classes.PupilClassStatusDto>> Class(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Classes.GetPupilClassQuery(await Linked(studentId))));

    [HttpGet("children/{studentId:guid}/report-cards")]
    public async Task<ActionResult<SMS.Application.Features.SchoolResults.ReportCardListDto>> ReportCards(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.SchoolResults.ListReportCardsQuery(await Linked(studentId))));

    [HttpGet("children/{studentId:guid}/report-cards/{semesterId:guid}")]
    public async Task<ActionResult<SMS.Application.Features.SchoolResults.ReportCardDto>> ReportCard(Guid studentId, Guid semesterId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.SchoolResults.GetReportCardQuery(await Linked(studentId), semesterId)));

    [HttpGet("children/{studentId:guid}/degree-audit")]
    public async Task<IActionResult> DegreeAudit(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.DegreeAudit.GetDegreeAuditQuery(await Linked(studentId))));
}
