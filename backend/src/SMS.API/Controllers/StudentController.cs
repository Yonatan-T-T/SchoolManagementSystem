using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.StudentPortal.DTOs;
using SMS.Application.Features.StudentPortal.Queries;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "StudentOnly")]
public class StudentController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IFileValidationService _fileValidationService;
    private readonly IFileStorageService _fileStorageService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISMSDbContext _dbContext;

    public StudentController(
        IMediator mediator,
        IFileValidationService fileValidationService,
        IFileStorageService fileStorageService,
        ICurrentUserService currentUserService,
        ISMSDbContext dbContext)
    {
        _mediator = mediator;
        _fileValidationService = fileValidationService;
        _fileStorageService = fileStorageService;
        _currentUserService = currentUserService;
        _dbContext = dbContext;
    }

    /// <summary>
    /// Resolves the {studentId} route value to a Student.Id and enforces ownership.
    /// Accepts "me", the caller's own Student.Id, or the caller's own User.Id.
    /// Anything else is rejected (403) unless the caller is a SuperAdmin, who may
    /// address any existing student by Student.Id or User.Id (404 if none exists).
    /// There is deliberately no fallback to a default student.
    /// </summary>
    private async Task<Guid> ResolveStudentIdAsync(string studentId, CancellationToken ct = default)
    {
        var ownStudentId = _currentUserService.StudentId;

        if (string.Equals(studentId, "me", StringComparison.OrdinalIgnoreCase))
        {
            return ownStudentId ?? throw new KeyNotFoundException("No student profile is linked to this account.");
        }

        if (!Guid.TryParse(studentId, out var requested))
        {
            throw new ArgumentException("Student identifier must be a GUID or 'me'.");
        }

        if (ownStudentId.HasValue &&
            (requested == ownStudentId.Value || requested == _currentUserService.UserId))
        {
            return ownStudentId.Value;
        }

        if (!_currentUserService.IsInRole("SuperAdmin"))
        {
            throw new ForbiddenAccessException("You may only access your own student record.");
        }

        var student = await _dbContext.Students
            .AsNoTracking()
            .Where(s => s.Id == requested || s.UserId == requested)
            .Select(s => new { s.Id })
            .FirstOrDefaultAsync(ct);

        return student?.Id ?? throw new KeyNotFoundException("Student not found.");
    }

    /// <summary>Same ownership rule for routes that carry a typed Guid.</summary>
    private Task<Guid> ResolveStudentIdAsync(Guid studentId) => ResolveStudentIdAsync(studentId.ToString());

    [HttpGet("{studentId}/dashboard")]
    public async Task<ActionResult<StudentDashboardDto>> GetDashboard(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentDashboardQuery(targetId)));
    }

    [HttpGet("{studentId}/available-sections")]
    public async Task<ActionResult<List<CourseRegistrationPreviewDto>>> GetAvailableSections(string studentId, [FromQuery] Guid? semesterId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);

        Guid targetSemester = semesterId ?? Guid.Empty;
        if (targetSemester == Guid.Empty)
        {
            targetSemester = await _dbContext.Semesters
                .AsNoTracking()
                .Where(s => s.IsCurrent)
                .Select(s => s.Id)
                .FirstOrDefaultAsync();
        }

        if (targetSemester == Guid.Empty)
            return Ok(new List<CourseRegistrationPreviewDto>());

        return Ok(await _mediator.Send(new GetAvailableCourseSectionsQuery(targetId, targetSemester)));
    }

    [HttpGet("{studentId}/attendance")]
    public async Task<ActionResult<List<SMS.Application.Features.Attendance.StudentAttendanceSummaryDto>>> GetAttendance(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new SMS.Application.Features.Attendance.GetStudentAttendanceQuery(targetId)));
    }

    /// <summary>K-12: the pupil's class this year and their daily-register totals.</summary>
    [HttpGet("{studentId}/class")]
    public async Task<ActionResult<SMS.Application.Features.Classes.PupilClassStatusDto>> GetClass(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new SMS.Application.Features.Classes.GetPupilClassQuery(targetId)));
    }

    /// <summary>K-12: the pupil's approved report cards (an empty list with a message while the school holds them for unpaid fees).</summary>
    [HttpGet("{studentId}/report-cards")]
    public async Task<ActionResult<SMS.Application.Features.SchoolResults.ReportCardListDto>> GetReportCards(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new SMS.Application.Features.SchoolResults.ListReportCardsQuery(targetId)));
    }

    [HttpGet("{studentId}/report-cards/{semesterId:guid}")]
    public async Task<ActionResult<SMS.Application.Features.SchoolResults.ReportCardDto>> GetReportCard(string studentId, Guid semesterId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new SMS.Application.Features.SchoolResults.GetReportCardQuery(targetId, semesterId)));
    }

    [HttpGet("{studentId}/degree-audit")]
    public async Task<ActionResult<SMS.Application.Features.DegreeAudit.DegreeAuditDto>> GetDegreeAudit(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new SMS.Application.Features.DegreeAudit.GetDegreeAuditQuery(targetId)));
    }

    public record GraduationApplyRequest(string? Note);

    [HttpPost("{studentId}/graduation-application")]
    public async Task<IActionResult> ApplyForGraduation(string studentId, [FromBody] GraduationApplyRequest? body)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        var id = await _mediator.Send(new SMS.Application.Features.DegreeAudit.ApplyForGraduationCommand(targetId, body?.Note));
        return Ok(new { id });
    }

    [HttpDelete("{studentId}/graduation-application")]
    public async Task<IActionResult> WithdrawGraduationApplication(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        await _mediator.Send(new SMS.Application.Features.DegreeAudit.WithdrawGraduationApplicationCommand(targetId));
        return NoContent();
    }

    [HttpGet("{studentId}/waitlist")]
    public async Task<ActionResult<List<SMS.Application.Features.Waitlist.WaitlistEntryDto>>> GetWaitlist(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Waitlist.GetStudentWaitlistQuery(await ResolveStudentIdAsync(studentId))));

    public record JoinWaitlistRequest(Guid CourseSectionId);

    [HttpPost("{studentId}/waitlist")]
    public async Task<IActionResult> JoinWaitlist(string studentId, [FromBody] JoinWaitlistRequest body)
    {
        var id = await _mediator.Send(new SMS.Application.Features.Waitlist.JoinWaitlistCommand(await ResolveStudentIdAsync(studentId), body.CourseSectionId));
        return Ok(new { id });
    }

    [HttpDelete("{studentId}/waitlist/{entryId:guid}")]
    public async Task<IActionResult> LeaveWaitlist(string studentId, Guid entryId)
    {
        await _mediator.Send(new SMS.Application.Features.Waitlist.LeaveWaitlistCommand(await ResolveStudentIdAsync(studentId), entryId));
        return NoContent();
    }

    [HttpGet("{studentId}/advising")]
    public async Task<ActionResult<SMS.Application.Features.Advising.StudentAdvisingDto>> GetAdvising(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Advising.GetStudentAdvisingQuery(await ResolveStudentIdAsync(studentId))));

    [HttpGet("{studentId}/transfer-credits")]
    public async Task<ActionResult<List<SMS.Application.Features.TransferCredit.TransferCreditDto>>> GetTransferCredits(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.TransferCredit.GetStudentTransferCreditsQuery(await ResolveStudentIdAsync(studentId))));

    public record SubmitTransferCreditRequest(string Institution, string ExternalCourseCode, string ExternalCourseTitle, int ExternalCredits, string? ExternalGrade, string? Note);

    [HttpPost("{studentId}/transfer-credits")]
    public async Task<IActionResult> SubmitTransferCredit(string studentId, [FromBody] SubmitTransferCreditRequest b)
    {
        var id = await _mediator.Send(new SMS.Application.Features.TransferCredit.SubmitTransferCreditCommand(
            await ResolveStudentIdAsync(studentId), b.Institution, b.ExternalCourseCode, b.ExternalCourseTitle, b.ExternalCredits, b.ExternalGrade, b.Note));
        return Ok(new { id });
    }

    [HttpGet("{studentId}/guardians")]
    public async Task<ActionResult<List<SMS.Application.Features.Guardians.GuardianDto>>> GetGuardians(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Guardians.GetStudentGuardiansQuery(await ResolveStudentIdAsync(studentId))));

    public record InviteGuardianRequest(string Email, string FirstName, string LastName, string Relationship);

    // ---- Online payments (simulated Chapa / Telebirr) -----------------------------------
    [HttpGet("{studentId}/online-payments/options")]
    public async Task<ActionResult<SMS.Application.Features.OnlinePayments.PaymentOptionsDto>> PaymentOptions(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.OnlinePayments.GetPaymentOptionsQuery(await ResolveStudentIdAsync(studentId))));

    [HttpGet("{studentId}/online-payments")]
    public async Task<ActionResult<List<SMS.Application.Features.OnlinePayments.OnlinePaymentDto>>> OnlinePayments(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.OnlinePayments.ListOnlinePaymentsQuery(await ResolveStudentIdAsync(studentId))));

    [HttpPost("{studentId}/online-payments")]
    public async Task<ActionResult<SMS.Application.Features.OnlinePayments.InitiatedPaymentDto>> StartOnlinePayment(string studentId, [FromBody] StartOnlinePaymentRequest b) =>
        Ok(await _mediator.Send(new SMS.Application.Features.OnlinePayments.InitiateOnlinePaymentCommand(
            await ResolveStudentIdAsync(studentId), _currentUserService.UserId ?? throw new ForbiddenAccessException(), b.Provider, b.Amount, b.Phone)));

    // ---- Discipline: the student's side of a conduct case ---------------------------------
    [HttpGet("{studentId}/discipline")]
    public async Task<ActionResult<List<SMS.Application.Features.Discipline.MyIncidentDto>>> MyDiscipline(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Discipline.ListMyIncidentsQuery(await ResolveStudentIdAsync(studentId))));

    [HttpPost("{studentId}/discipline/{incidentId:guid}/statement")]
    public async Task<IActionResult> DisciplineStatement(string studentId, Guid incidentId, [FromBody] TextRequest b)
    {
        await _mediator.Send(new SMS.Application.Features.Discipline.AddStatementCommand(await ResolveStudentIdAsync(studentId), incidentId, b.Text));
        return NoContent();
    }

    [HttpPost("{studentId}/discipline/{incidentId:guid}/appeal")]
    public async Task<IActionResult> DisciplineAppeal(string studentId, Guid incidentId, [FromBody] TextRequest b)
    {
        await _mediator.Send(new SMS.Application.Features.Discipline.AppealIncidentCommand(await ResolveStudentIdAsync(studentId), incidentId, b.Text));
        return NoContent();
    }

    /// <summary>The student's own consent: only they (or an admin) can open their record to a parent or guardian.</summary>
    [HttpPost("{studentId}/guardians")]
    public async Task<IActionResult> InviteGuardian(string studentId, [FromBody] InviteGuardianRequest b)
    {
        var id = await _mediator.Send(new SMS.Application.Features.Guardians.InviteGuardianCommand(
            await ResolveStudentIdAsync(studentId), _currentUserService.UserId ?? throw new SMS.Application.Common.Exceptions.ForbiddenAccessException(), b.Email, b.FirstName, b.LastName, b.Relationship));
        return Ok(new { id });
    }

    [HttpDelete("{studentId}/guardians/{linkId:guid}")]
    public async Task<IActionResult> RevokeGuardian(string studentId, Guid linkId)
    {
        await _mediator.Send(new SMS.Application.Features.Guardians.RevokeGuardianCommand(await ResolveStudentIdAsync(studentId), linkId));
        return NoContent();
    }

    [HttpGet("{studentId}/evaluations")]
    public async Task<ActionResult<List<SMS.Application.Features.Evaluations.PendingEvaluationDto>>> GetEvaluations(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Evaluations.GetPendingEvaluationsQuery(await ResolveStudentIdAsync(studentId))));

    public record SubmitEvaluationRequest(int Clarity, int Organization, int FairAssessment, int Support, int Overall, string? Comment);

    [HttpPost("{studentId}/evaluations/{enrollmentId:guid}")]
    public async Task<IActionResult> SubmitEvaluation(string studentId, Guid enrollmentId, [FromBody] SubmitEvaluationRequest b)
    {
        await _mediator.Send(new SMS.Application.Features.Evaluations.SubmitEvaluationCommand(
            await ResolveStudentIdAsync(studentId), enrollmentId, b.Clarity, b.Organization, b.FairAssessment, b.Support, b.Overall, b.Comment));
        return NoContent();
    }

    [HttpGet("{studentId}/enrollment-letter")]
    public async Task<ActionResult<SMS.Application.Features.Documents.EnrollmentLetterDto>> GetEnrollmentLetter(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Documents.GetEnrollmentLetterQuery(await ResolveStudentIdAsync(studentId))));

    [HttpGet("{studentId}/documents")]
    public async Task<ActionResult<List<SMS.Application.Features.Documents.IssuedDocumentDto>>> GetDocuments(string studentId) =>
        Ok(await _mediator.Send(new SMS.Application.Features.Documents.ListStudentDocumentsQuery(await ResolveStudentIdAsync(studentId))));

    [HttpGet("{studentId}/enrollments")]
    public async Task<ActionResult<List<EnrolledSectionSummaryDto>>> GetEnrollments(string studentId, [FromQuery] Guid? semesterId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentEnrollmentsQuery(targetId, semesterId)));
    }

    /// <summary>Accepts either a bare JSON array of section ids or { "courseSectionIds": [...] }.</summary>
    [HttpPost("{studentId}/register")]
    public async Task<ActionResult<RegistrationResultDto>> RegisterCourses(string studentId, [FromBody] System.Text.Json.JsonElement body)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);

        System.Text.Json.JsonElement array = body;
        if (body.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            if (!body.TryGetProperty("courseSectionIds", out array))
                return BadRequest("courseSectionIds is required.");
        }

        if (array.ValueKind != System.Text.Json.JsonValueKind.Array)
            return BadRequest("Expected an array of course section ids.");

        var sectionIds = new List<Guid>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != System.Text.Json.JsonValueKind.String || !Guid.TryParse(item.GetString(), out var id))
                return BadRequest("Every course section id must be a valid GUID.");
            sectionIds.Add(id);
        }

        return Ok(await _mediator.Send(new RegisterCoursesCommand(targetId, sectionIds)));
    }

    /// <summary>
    /// Drops a course. EnrollmentId may be the enrollment's id, or the id of a section the student
    /// is currently enrolled in (a student has at most one active enrollment per section).
    /// </summary>
    [HttpPost("{studentId}/drop")]
    public async Task<ActionResult<RegistrationResultDto>> DropCourse(string studentId, [FromBody] DropCourseRequest request)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);

        if (!Guid.TryParse(request.EnrollmentId, out var requestedId))
            return BadRequest("EnrollmentId must be a valid GUID.");

        var enrollmentId = await _dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == targetId &&
                        (e.Id == requestedId ||
                         (e.CourseSectionId == requestedId && e.Status == SMS.Domain.Enums.EnrollmentStatus.Enrolled)))
            .OrderBy(e => e.Id == requestedId ? 0 : 1)
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync();

        if (enrollmentId is null)
            throw new KeyNotFoundException("Enrollment record not found.");

        return Ok(await _mediator.Send(new DropCourseCommand(targetId, enrollmentId.Value, request.Reason)));
    }

    [HttpGet("{studentId}/grades")]
    public async Task<ActionResult<StudentGradeReportDto>> GetGrades(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentGradesQuery(targetId)));
    }

    [HttpGet("{studentId}/transcript")]
    public async Task<ActionResult<VerifiableTranscriptDto>> GetTranscript(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetOfficialTranscriptQuery(targetId)));
    }

    [HttpGet("{studentId}/invoices")]
    public async Task<ActionResult<List<StudentInvoiceDto>>> GetInvoices(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentInvoicesQuery(targetId)));
    }

    [HttpGet("{studentId}/payments")]
    public async Task<ActionResult<List<StudentPaymentDto>>> GetPayments(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentPaymentsQuery(targetId)));
    }

    [HttpPost("{studentId}/upload-deposit-slip")]
    public async Task<ActionResult<Guid>> UploadDepositSlip(string studentId, [FromBody] UploadDepositSlipCommand request)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(request with { StudentId = targetId }));
    }

    [HttpGet("{studentId}/exams")]
    public async Task<ActionResult<List<StudentExamListItemDto>>> GetExams(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentExamsQuery(targetId)));
    }

    [HttpGet("{studentId}/assignments")]
    public async Task<ActionResult<List<StudentAssignmentDto>>> GetAssignments(string studentId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetStudentAssignmentsQuery(targetId)));
    }

    /// <summary>Multipart deposit-slip upload: the file is validated and stored server-side; the payment waits for cashier verification.</summary>
    [HttpPost("{studentId}/deposit-slips")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<Guid>> UploadDepositSlipFile(string studentId, [FromForm] UploadDepositSlipFileRequest request)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        if (request.File == null || request.File.Length == 0)
            return BadRequest("A deposit slip file is required.");

        using var stream = request.File.OpenReadStream();
        var validation = _fileValidationService.ValidateFile(
            stream, request.File.FileName, request.File.Length, 10 * 1024 * 1024,
            new[] { ".pdf", ".jpg", ".jpeg", ".png" });
        if (!validation.IsValid)
            return BadRequest(validation.ErrorMessage);

        Guid semesterId = request.SemesterId ?? Guid.Empty;
        if (semesterId == Guid.Empty)
        {
            semesterId = await _dbContext.Semesters.AsNoTracking()
                .Where(s => s.IsCurrent).Select(s => s.Id).FirstOrDefaultAsync();
            if (semesterId == Guid.Empty)
                return BadRequest("There is no current semester to apply this payment to.");
        }

        string storageUrl = await _fileStorageService.SaveFileAsync(stream, validation.SanitizedFileName!, $"deposit-slips/{targetId}");

        var paymentId = await _mediator.Send(new UploadDepositSlipCommand(
            targetId, semesterId, request.Amount, request.Currency ?? SMS.Domain.ValueObjects.Money.DefaultCurrency, request.BankReferenceNumber, storageUrl));
        return Ok(paymentId);
    }

    [HttpGet("{studentId}/modules/{courseSectionId:guid}")]
    public async Task<ActionResult<List<CourseModuleDto>>> GetModules(string studentId, Guid courseSectionId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new GetCourseModulesQuery(targetId, courseSectionId)));
    }

    [HttpPost("{studentId}/assignments/submit")]
    public async Task<ActionResult<AssignmentSubmissionDto>> SubmitAssignment(string studentId, [FromBody] SubmitAssignmentCommand request)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(request with { StudentId = targetId }));
    }

    [HttpPost("{studentId}/assignments/{assignmentId:guid}/upload")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<AssignmentSubmissionDto>> UploadAssignmentSubmission(
        string studentId,
        Guid assignmentId,
        [FromForm] UploadAssignmentFileRequest request)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        if (request.File == null || request.File.Length == 0)
            return BadRequest("Assignment file must be provided.");

        using var stream = request.File.OpenReadStream();
        var validation = _fileValidationService.ValidateFile(
            stream,
            request.File.FileName,
            request.File.Length,
            25 * 1024 * 1024,
            new[] { ".pdf", ".docx", ".pptx", ".xlsx", ".zip", ".txt" });

        if (!validation.IsValid)
            return BadRequest(validation.ErrorMessage);

        string storageUrl = await _fileStorageService.SaveFileAsync(
            stream,
            validation.SanitizedFileName!,
            $"assignments/{assignmentId}");

        var command = new SubmitAssignmentCommand(
            targetId,
            assignmentId,
            storageUrl,
            validation.SanitizedFileName ?? request.File.FileName,
            request.File.Length);

        return Ok(await _mediator.Send(command));
    }

    [HttpPost("{studentId:guid}/exams/{examId:guid}/start")]
    public async Task<ActionResult<ExamSittingDto>> StartExam(Guid studentId, Guid examId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new StartExamSittingCommand(targetId, examId)));
    }

    [HttpPost("{studentId:guid}/exams/answer")]
    public async Task<ActionResult<bool>> SubmitExamAnswer(Guid studentId, [FromBody] SubmitExamAnswerCommand request)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        if (targetId != request.StudentId && studentId != request.StudentId)
            return BadRequest("Mismatched student ID in URL and body.");

        return Ok(await _mediator.Send(request with { StudentId = targetId }));
    }

    [HttpPost("{studentId:guid}/exams/{examSittingId:guid}/finish")]
    public async Task<ActionResult<decimal>> FinishExam(Guid studentId, Guid examSittingId)
    {
        Guid targetId = await ResolveStudentIdAsync(studentId);
        return Ok(await _mediator.Send(new FinishExamSittingCommand(targetId, examSittingId)));
    }
}

public record StartOnlinePaymentRequest(SMS.Domain.Entities.Finance.OnlinePaymentProvider Provider, decimal Amount, string? Phone);
public record TextRequest(string Text);
public record DropCourseRequest(string EnrollmentId, string? Reason);
public record UploadAssignmentFileRequest(IFormFile File);
public record UploadDepositSlipFileRequest(IFormFile File, decimal Amount, string BankReferenceNumber, Guid? SemesterId = null, string? Currency = null);
