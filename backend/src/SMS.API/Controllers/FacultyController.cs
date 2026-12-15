using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.FacultyPortal.Commands;
using SMS.Application.Features.FacultyPortal.DTOs;
using SMS.Application.Features.FacultyPortal.Queries;
using SMS.Domain.Enums;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "FacultyPortal")]
public class FacultyController : SmsControllerBase
{
    private readonly IMediator _mediator;
    private readonly IFileValidationService _fileValidationService;
    private readonly IFileStorageService _fileStorageService;
    private readonly ICurrentUserService _currentUserService;

    public FacultyController(
        IMediator mediator,
        IFileValidationService fileValidationService,
        IFileStorageService fileStorageService,
        ICurrentUserService currentUserService)
    {
        _mediator = mediator;
        _fileValidationService = fileValidationService;
        _fileStorageService = fileStorageService;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// A teacher may only act on their own faculty record. Department heads, deans and admins may
    /// read other faculty records (oversight) but never act on their behalf.
    /// </summary>
    private void EnsureFacultyAccess(Guid facultyUserId, bool write = true)
    {
        if (CurrentUser.UserId == facultyUserId || CurrentUser.IsInRole("SuperAdmin"))
            return;

        if (!write && (CurrentUser.IsInRole("Dean") || CurrentUser.IsInRole("DepartmentHead")))
            return;

        throw new SMS.Application.Common.Exceptions.ForbiddenAccessException("You may only access your own faculty workspace.");
    }

    [HttpGet("{facultyUserId:guid}/dashboard")]
    public async Task<ActionResult<FacultyDashboardDto>> GetDashboard(Guid facultyUserId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        var result = await _mediator.Send(new GetFacultyDashboardQuery(facultyUserId));
        return Ok(result);
    }

    [HttpGet("{facultyUserId:guid}/sections")]
    public async Task<ActionResult<List<AssignedSectionDto>>> GetAssignedSections(Guid facultyUserId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        var result = await _mediator.Send(new GetAssignedSectionsQuery(facultyUserId));
        return Ok(result);
    }

    public record AttendanceMarksRequest(List<SMS.Application.Features.Attendance.AttendanceMarkDto> Marks);

    [HttpGet("{facultyUserId:guid}/sections/{courseSectionId:guid}/attendance")]
    public async Task<ActionResult<SMS.Application.Features.Attendance.AttendanceSheetDto>> GetAttendance(
        Guid facultyUserId, Guid courseSectionId, [FromQuery] DateOnly? date)
    {
        EnsureFacultyAccess(facultyUserId, write: true); // the sheet is the instructor's working document
        return Ok(await _mediator.Send(new SMS.Application.Features.Attendance.GetAttendanceSheetQuery(
            facultyUserId, courseSectionId, date ?? DateOnly.FromDateTime(DateTime.UtcNow))));
    }

    [HttpPut("{facultyUserId:guid}/sections/{courseSectionId:guid}/attendance")]
    public async Task<ActionResult<int>> SaveAttendance(Guid facultyUserId, Guid courseSectionId, [FromQuery] DateOnly date, [FromBody] AttendanceMarksRequest request)
    {
        EnsureFacultyAccess(facultyUserId, write: true);
        return Ok(await _mediator.Send(new SMS.Application.Features.Attendance.SaveAttendanceCommand(facultyUserId, courseSectionId, date, request.Marks)));
    }

    [HttpGet("{facultyUserId:guid}/sections/{courseSectionId:guid}/gradebook")]
    public async Task<ActionResult<SectionGradebookDto>> GetGradebook(Guid facultyUserId, Guid courseSectionId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        var result = await _mediator.Send(new GetSectionGradebookQuery(facultyUserId, courseSectionId));
        return Ok(result);
    }

    [HttpPut("{facultyUserId:guid}/grades/{gradeRecordId:guid}")]
    public async Task<ActionResult<bool>> UpdateGrade(Guid facultyUserId, Guid gradeRecordId, [FromBody] UpdateGradeRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        var result = await _mediator.Send(new UpdateStudentGradeCommand(facultyUserId, gradeRecordId, request.ContinuousScore, request.ExamScore));
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/sections/{courseSectionId:guid}/submit-grades")]
    public async Task<ActionResult<bool>> SubmitSectionGrades(Guid facultyUserId, Guid courseSectionId)
    {
        EnsureFacultyAccess(facultyUserId);
        var result = await _mediator.Send(new SubmitSectionGradesCommand(facultyUserId, courseSectionId));
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/grades/request-change")]
    public async Task<ActionResult<Guid>> RequestGradeChange(Guid facultyUserId, [FromBody] RequestGradeChangeCommand request)
    {
        EnsureFacultyAccess(facultyUserId);
        if (facultyUserId != request.FacultyUserId)
            return BadRequest("Mismatched faculty user ID.");

        var result = await _mediator.Send(request);
        return Ok(result);
    }

    [HttpGet("{facultyUserId:guid}/sections/{courseSectionId:guid}/materials")]
    public async Task<ActionResult<List<SectionMaterialDto>>> GetMaterials(Guid facultyUserId, Guid courseSectionId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        var result = await _mediator.Send(new GetSectionMaterialsQuery(facultyUserId, courseSectionId));
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/sections/{courseSectionId:guid}/materials")]
    public async Task<ActionResult<Guid>> UploadMaterial(Guid facultyUserId, Guid courseSectionId, [FromBody] UploadMaterialRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        var command = new UploadCourseMaterialCommand(
            facultyUserId,
            courseSectionId,
            request.Title,
            request.Description,
            request.DisplayOrder,
            request.OriginalFileName,
            request.StorageUrl,
            request.FileSizeBytes,
            request.ContentType);

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/sections/{courseSectionId:guid}/materials/upload")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<Guid>> UploadMaterialFile(
        Guid facultyUserId,
        Guid courseSectionId,
        [FromForm] UploadMaterialFileRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        if (request.File == null || request.File.Length == 0)
            return BadRequest("File must be provided.");

        using var stream = request.File.OpenReadStream();
        var validation = _fileValidationService.ValidateFile(
            stream,
            request.File.FileName,
            request.File.Length,
            25 * 1024 * 1024,
            new[] { ".pdf", ".docx", ".pptx", ".xlsx", ".png", ".jpg", ".jpeg", ".zip", ".txt" });

        if (!validation.IsValid)
            return BadRequest(validation.ErrorMessage);

        string storageUrl = await _fileStorageService.SaveFileAsync(
            stream,
            validation.SanitizedFileName!,
            $"course-modules/{courseSectionId}");

        var command = new UploadCourseMaterialCommand(
            facultyUserId,
            courseSectionId,
            request.Title,
            request.Description ?? string.Empty,
            request.DisplayOrder,
            request.File.FileName,
            storageUrl,
            request.File.Length,
            validation.DetectedContentType ?? "application/octet-stream");

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/sections/{courseSectionId:guid}/announcements")]
    public async Task<ActionResult<Guid>> CreateAnnouncement(
        Guid facultyUserId,
        Guid courseSectionId,
        [FromBody] CreateAnnouncementRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        var command = new CreateCourseAnnouncementCommand(
            facultyUserId,
            courseSectionId,
            request.Title,
            request.ContentHtml,
            request.IsPinned);

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/sections/{courseSectionId:guid}/assignments")]
    public async Task<ActionResult<Guid>> CreateAssignment(
        Guid facultyUserId,
        Guid courseSectionId,
        [FromBody] CreateAssignmentRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        var command = new CreateAssignmentCommand(
            facultyUserId,
            courseSectionId,
            request.Title,
            request.DescriptionHtml,
            request.MaxScore,
            request.WeightPercentage ?? 10.0m,
            request.DeadlineUtc,
            request.AllowLateSubmission ?? true);

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("{facultyUserId:guid}/assignments/{assignmentId:guid}/submissions")]
    public async Task<ActionResult<List<AssignmentSubmissionDetailDto>>> GetSubmissions(Guid facultyUserId, Guid assignmentId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        var result = await _mediator.Send(new GetAssignmentSubmissionsQuery(facultyUserId, assignmentId));
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/submissions/{submissionId:guid}/grade")]
    public async Task<ActionResult<bool>> GradeSubmission(
        Guid facultyUserId,
        Guid submissionId,
        [FromBody] GradeSubmissionRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        var command = new GradeAssignmentSubmissionCommand(facultyUserId, submissionId, request.Score, request.Feedback);
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/sections/{courseSectionId:guid}/exams")]
    public async Task<ActionResult<Guid>> CreateExam(
        Guid facultyUserId,
        Guid courseSectionId,
        [FromBody] CreateExamCommand request)
    {
        EnsureFacultyAccess(facultyUserId);
        if (facultyUserId != request.FacultyUserId || courseSectionId != request.CourseSectionId)
            return BadRequest("Mismatched route parameters.");

        var result = await _mediator.Send(request);
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/exams/{examId:guid}/publish")]
    public async Task<ActionResult<bool>> PublishExam(Guid facultyUserId, Guid examId)
    {
        EnsureFacultyAccess(facultyUserId);
        var result = await _mediator.Send(new PublishExamCommand(facultyUserId, examId));
        return Ok(result);
    }

    public record GradeExamAnswerRequest(decimal Points, string? Comments);

    [HttpGet("{facultyUserId:guid}/sections/{courseSectionId:guid}/assignments")]
    public async Task<ActionResult<List<SMS.Application.Features.FacultyPortal.ExamGrading.SectionAssignmentDto>>> GetSectionAssignments(Guid facultyUserId, Guid courseSectionId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        return Ok(await _mediator.Send(new SMS.Application.Features.FacultyPortal.ExamGrading.GetSectionAssignmentsQuery(facultyUserId, courseSectionId)));
    }

    [HttpGet("{facultyUserId:guid}/sections/{courseSectionId:guid}/exams")]
    public async Task<ActionResult<List<SMS.Application.Features.FacultyPortal.ExamGrading.SectionExamDto>>> GetSectionExams(Guid facultyUserId, Guid courseSectionId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        return Ok(await _mediator.Send(new SMS.Application.Features.FacultyPortal.ExamGrading.GetSectionExamsQuery(facultyUserId, courseSectionId)));
    }

    [HttpGet("{facultyUserId:guid}/exams/{examId:guid}/results")]
    public async Task<ActionResult<SMS.Application.Features.FacultyPortal.ExamGrading.ExamResultsDto>> GetExamResults(Guid facultyUserId, Guid examId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        return Ok(await _mediator.Send(new SMS.Application.Features.FacultyPortal.ExamGrading.GetExamResultsQuery(facultyUserId, examId)));
    }

    [HttpPost("{facultyUserId:guid}/exams/answers/{answerId:guid}/grade")]
    public async Task<ActionResult<decimal>> GradeExamAnswer(Guid facultyUserId, Guid answerId, [FromBody] GradeExamAnswerRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        return Ok(await _mediator.Send(new SMS.Application.Features.FacultyPortal.ExamGrading.GradeExamAnswerCommand(facultyUserId, answerId, request.Points, request.Comments)));
    }

    [HttpPost("{facultyUserId:guid}/exams/{examId:guid}/unpublish")]
    public async Task<ActionResult<bool>> UnpublishExam(Guid facultyUserId, Guid examId)
    {
        EnsureFacultyAccess(facultyUserId);
        return Ok(await _mediator.Send(new SMS.Application.Features.FacultyPortal.ExamGrading.UnpublishExamCommand(facultyUserId, examId)));
    }

    [HttpGet("{facultyUserId:guid}/leave")]
    public async Task<ActionResult<List<FacultyLeaveRequestDto>>> GetLeaveRequests(Guid facultyUserId)
    {
        EnsureFacultyAccess(facultyUserId, write: false);
        var result = await _mediator.Send(new GetFacultyLeaveHistoryQuery(facultyUserId));
        return Ok(result);
    }

    [HttpPost("{facultyUserId:guid}/leave")]
    public async Task<ActionResult<Guid>> ApplyForLeave(
        Guid facultyUserId,
        [FromBody] ApplyForLeaveRequest request)
    {
        EnsureFacultyAccess(facultyUserId);
        var command = new SubmitFacultyLeaveRequestCommand(
            facultyUserId,
            Guid.Empty, // replaced by the faculty record's own department in the handler
            request.LeaveType,
            request.StartDate,
            request.EndDate,
            request.Reason,
            request.SubstituteFacultyUserId);

        var result = await _mediator.Send(command);
        return Ok(result);
    }
}

public record UpdateGradeRequest(decimal ContinuousScore, decimal ExamScore);
public record UploadMaterialFileRequest(IFormFile File, string Title, string? Description = null, int DisplayOrder = 1);
public record UploadMaterialRequest(string Title, string Description, int DisplayOrder, string OriginalFileName, string StorageUrl, long FileSizeBytes, string ContentType);
public record CreateAnnouncementRequest(string Title, string ContentHtml, bool IsPinned);
public record CreateAssignmentRequest(string Title, string DescriptionHtml, decimal MaxScore, DateTime DeadlineUtc, string[]? AllowedExtensions = null, decimal? WeightPercentage = null, bool? AllowLateSubmission = null);
public record GradeSubmissionRequest(decimal Score, string? Feedback);
public record ApplyForLeaveRequest(LeaveType LeaveType, DateOnly StartDate, DateOnly EndDate, string Reason, Guid? SubstituteFacultyUserId, Guid? DepartmentId = null);
