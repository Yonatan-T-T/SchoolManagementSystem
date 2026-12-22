using Microsoft.EntityFrameworkCore;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Application.Features.RegistrarPortal.Queries;
using SMS.Application.Features.StudentPortal.DTOs;
using SMS.Application.Features.StudentPortal.Queries;
using SMS.Domain.Enums;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "RegistrarOnly")]
public class RegistrarController : SmsControllerBase
{
    private readonly IMediator _mediator;

    public RegistrarController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("students/{studentId:guid}/degree-audit")]
    public async Task<ActionResult<SMS.Application.Features.DegreeAudit.DegreeAuditDto>> GetDegreeAudit(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.DegreeAudit.GetDegreeAuditQuery(studentId)));

    [HttpGet("graduation-applications")]
    public async Task<ActionResult<List<SMS.Application.Features.DegreeAudit.GraduationApplicationDto>>> GetGraduationApplications([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = SMS.Application.Common.PageRequest.DefaultSize) =>
        SMS.API.Common.PagedResponse.OkPaged(this, await _mediator.Send(new SMS.Application.Features.DegreeAudit.ListGraduationApplicationsQuery(status, new SMS.Application.Common.PageRequest(page, pageSize))));

    public record ReviewGraduationRequest(bool Approve, string? Note);

    [HttpPost("graduation-applications/{id:guid}/review")]
    public async Task<IActionResult> ReviewGraduation(Guid id, [FromBody] ReviewGraduationRequest body)
    {
        await _mediator.Send(new SMS.Application.Features.DegreeAudit.ReviewGraduationApplicationCommand(id, ActorId, body.Approve, body.Note));
        return NoContent();
    }

    [HttpGet("programs/{programId:guid}/requirements")]
    public async Task<ActionResult<SMS.Application.Features.DegreeAudit.ProgramRequirementsDto>> GetRequirements(Guid programId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.DegreeAudit.GetProgramRequirementsQuery(programId)));

    public record SetRequirementsRequest(List<Guid> CourseIds);

    [HttpPut("programs/{programId:guid}/requirements")]
    public async Task<ActionResult<SMS.Application.Features.DegreeAudit.ProgramRequirementsDto>> SetRequirements(Guid programId, [FromBody] SetRequirementsRequest body) =>
        Ok(await _mediator.Send(new SMS.Application.Features.DegreeAudit.SetProgramRequirementsCommand(programId, body.CourseIds ?? new())));

    public record AssignAdvisorRequest(Guid? AdvisorUserId);
    public record AssignProgramAdvisorRequest(Guid AdvisorUserId);

    [HttpPut("students/{studentId:guid}/advisor")]
    public async Task<IActionResult> AssignAdvisor(Guid studentId, [FromBody] AssignAdvisorRequest body)
    {
        await _mediator.Send(new SMS.Application.Features.Advising.AssignAdvisorCommand(studentId, body.AdvisorUserId));
        return NoContent();
    }

    [HttpPost("programs/{programId:guid}/assign-advisor")]
    public async Task<ActionResult<int>> AssignProgramAdvisor(Guid programId, [FromBody] AssignProgramAdvisorRequest body) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Advising.AssignAdvisorToProgramCommand(programId, body.AdvisorUserId)));

    [HttpGet("advisors")]
    public async Task<ActionResult<List<SMS.Application.Features.Advising.AdvisorLookupDto>>> GetAdvisors() =>
        Ok(await _mediator.Send(new SMS.Application.Features.Advising.ListAdvisorsQuery()));

    [HttpGet("transfer-credits")]
    public async Task<ActionResult<List<SMS.Application.Features.TransferCredit.TransferCreditDto>>> GetTransferCredits([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = SMS.Application.Common.PageRequest.DefaultSize) =>
        SMS.API.Common.PagedResponse.OkPaged(this, await _mediator.Send(new SMS.Application.Features.TransferCredit.ListTransferCreditsQuery(status, new SMS.Application.Common.PageRequest(page, pageSize))));

    public record ReviewTransferCreditRequest(bool Approve, Guid? MappedCourseId, int CreditsAwarded, string? Note);

    [HttpPost("transfer-credits/{id:guid}/review")]
    public async Task<IActionResult> ReviewTransferCredit(Guid id, [FromBody] ReviewTransferCreditRequest b)
    {
        await _mediator.Send(new SMS.Application.Features.TransferCredit.ReviewTransferCreditCommand(id, ActorId, b.Approve, b.MappedCourseId, b.CreditsAwarded, b.Note));
        return NoContent();
    }

    [HttpGet("students/{studentId:guid}/guardians")]
    public async Task<ActionResult<List<SMS.Application.Features.Guardians.GuardianDto>>> GetStudentGuardians(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Guardians.GetStudentGuardiansQuery(studentId)));

    [HttpDelete("students/{studentId:guid}/guardians/{linkId:guid}")]
    public async Task<IActionResult> RevokeStudentGuardian(Guid studentId, Guid linkId)
    {
        await _mediator.Send(new SMS.Application.Features.Guardians.RevokeGuardianCommand(studentId, linkId));
        return NoContent();
    }

    [HttpGet("students/{studentId:guid}/documents")]
    public async Task<ActionResult<List<SMS.Application.Features.Documents.IssuedDocumentDto>>> GetStudentDocuments(Guid studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Documents.ListStudentDocumentsQuery(studentId)));

    public record RevokeDocumentRequest(string Reason);

    [HttpPost("documents/{code}/revoke")]
    public async Task<IActionResult> RevokeDocument(string code, [FromBody] RevokeDocumentRequest body)
    {
        await _mediator.Send(new SMS.Application.Features.Documents.RevokeDocumentCommand(code, body.Reason));
        return NoContent();
    }

    [HttpGet("students")]
    public async Task<ActionResult<List<StudentSummaryDto>>> GetStudents(
        [FromQuery] string? search,
        [FromQuery] Guid? programId,
        [FromQuery] AcademicStanding? standing,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        // Paged: X-Total-Count carries the full match count so the client can render pages.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        Response.Headers["X-Total-Count"] = (await _mediator.Send(new CountStudentsQuery(search, programId, standing))).ToString();
        Response.Headers["Access-Control-Expose-Headers"] = "X-Total-Count";
        return Ok(await _mediator.Send(new GetAllStudentsQuery(search, programId, standing, (page - 1) * pageSize, pageSize)));
    }

    [HttpGet("students/{studentId:guid}")]
    public async Task<ActionResult<StudentSummaryDto>> GetStudent(Guid studentId)
    {
        var result = await _mediator.Send(new GetStudentByIdQuery(studentId));
        return Ok(result);
    }

    [HttpGet("students/{studentId:guid}/transcript")]
    public async Task<ActionResult<VerifiableTranscriptDto>> GetOfficialTranscript(Guid studentId)
    {
        var result = await _mediator.Send(new GetOfficialTranscriptQuery(studentId));
        return Ok(result);
    }

    [HttpPost("students/admit")]
    public async Task<ActionResult<StudentSummaryDto>> AdmitStudent([FromBody] AdmitStudentRequest request)
    {
        // The registrar never sees or sets a password: the account starts with an unguessable one and the student
        // chooses their own from an emailed link. A school pupil may have no email (required in a university, checked
        // by the command): they get a sign-in slip from the school office instead.
        string throwaway = "Aa1!" + Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        var result = await _mediator.Send(new AdmitStudentCommand(
            request.FirstName, request.LastName, request.Email, throwaway,
            request.PhoneNumber, request.NationalId, request.ProgramId, request.AdmissionDate, request.CurrentSemesterId));
        if (!string.IsNullOrWhiteSpace(request.Email))
            await _mediator.Send(new SMS.Application.Features.Auth.Commands.RequestPasswordResetCommand(request.Email));
        return Ok(result);
    }

    [HttpGet("students/{studentId:guid}/holds/academic")]
    public async Task<ActionResult<List<AcademicHoldDto>>> GetAcademicHolds(Guid studentId, [FromServices] SMS.Application.Common.Interfaces.ISMSDbContext db)
    {
        var holds = await db.AcademicHolds.AsNoTracking()
            .Where(h => h.StudentId == studentId && h.IsActive)
            .OrderByDescending(h => h.PlacedAtUtc)
            .Select(h => new AcademicHoldDto(h.Id, h.Reason, h.PlacedAtUtc))
            .ToListAsync();
        return Ok(holds);
    }

    [HttpPut("students/{studentId:guid}/academic-standing")]
    public async Task<ActionResult<bool>> SetAcademicStanding(Guid studentId, [FromBody] SetAcademicStandingRequest request)
    {
        var result = await _mediator.Send(new SetAcademicStandingCommand(studentId, request.Standing, request.Reason));
        return Ok(result);
    }

    [HttpPost("students/{studentId:guid}/holds/academic")]
    public async Task<ActionResult<Guid>> ApplyAcademicHold(Guid studentId, [FromBody] ApplyAcademicHoldRequest request)
    {
        var result = await _mediator.Send(new ApplyAcademicHoldCommand(studentId, request.Reason, ActorId));
        return Ok(result);
    }

    [HttpPost("holds/academic/{holdId:guid}/release")]
    public async Task<ActionResult<bool>> ReleaseAcademicHold(Guid holdId, [FromBody] ReleaseAcademicHoldRequest request)
    {
        var result = await _mediator.Send(new ReleaseAcademicHoldCommand(holdId, ActorId));
        return Ok(result);
    }

    [HttpPost("calendar")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.CanConfigureCalendar)]
    public async Task<ActionResult<Guid>> ConfigureCalendar([FromBody] ConfigureAcademicCalendarCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("semesters")]
    public async Task<ActionResult<List<SemesterDetailDto>>> GetSemesters()
    {
        var result = await _mediator.Send(new GetActiveSemestersQuery());
        return Ok(result);
    }

    [HttpGet("courses")]
    public async Task<ActionResult<List<CourseDetailDto>>> GetCourses([FromQuery] Guid? departmentId)
    {
        var result = await _mediator.Send(new GetAllCoursesQuery(departmentId));
        return Ok(result);
    }

    [HttpPost("courses")]
    public async Task<ActionResult<Guid>> CreateCourse([FromBody] CreateCourseCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("courses/{courseId:guid}/prerequisites")]
    public async Task<ActionResult<bool>> ConfigurePrerequisite(Guid courseId, [FromBody] ConfigurePrerequisiteRequest request)
    {
        var result = await _mediator.Send(new ConfigureCoursePrerequisiteCommand(courseId, request.PrerequisiteCourseId, request.Type, request.MinimumGrade));
        return Ok(result);
    }

    [HttpPost("sections")]
    public async Task<ActionResult<Guid>> CreateSection([FromBody] CreateCourseSectionCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("grades/change-requests")]
    public async Task<ActionResult<List<PendingGradeChangeDto>>> GetGradeChangeRequests([FromQuery] int page = 1, [FromQuery] int pageSize = SMS.Application.Common.PageRequest.DefaultSize)
    {
        return SMS.API.Common.PagedResponse.OkPaged(this, await _mediator.Send(new GetPendingGradeChangeRequestsQuery(new SMS.Application.Common.PageRequest(page, pageSize))));
    }

    [HttpPost("grades/change-requests/{requestId:guid}/review")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.CanApproveGradeChange)]
    public async Task<ActionResult<bool>> ReviewGradeChange(Guid requestId, [FromBody] ReviewGradeChangeRequest request)
    {
        var result = await _mediator.Send(new ReviewGradeChangeRequestCommand(requestId, ActorId, request.Approved, request.Notes));
        return Ok(result);
    }

    [HttpPost("grades/publish")]
    public async Task<ActionResult<int>> PublishGrades([FromBody] PublishGradesRequest request)
    {
        var result = await _mediator.Send(new PublishSemesterGradesCommand(request.SemesterId, ActorId));
        return Ok(result);
    }
}

public record SetAcademicStandingRequest(AcademicStanding Standing, string Reason);
public record ApplyAcademicHoldRequest(string Reason);
public record ReleaseAcademicHoldRequest();
public record ConfigurePrerequisiteRequest(Guid PrerequisiteCourseId, PrerequisiteType Type, string MinimumGrade);
public record ReviewGradeChangeRequest(bool Approved, string? Notes);
public record PublishGradesRequest(Guid SemesterId);

public record AdmitStudentRequest(string FirstName, string LastName, string? Email, string? PhoneNumber, string? NationalId, Guid ProgramId, DateOnly AdmissionDate, Guid? CurrentSemesterId = null);
public record AcademicHoldDto(Guid Id, string Reason, DateTime PlacedAtUtc);
