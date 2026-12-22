using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.SchoolResults;

namespace SMS.API.Controllers;

/// <summary>
/// K-12 marks, semester results, report cards and promotion. Who may do what is checked per subject class or class (the subject's
/// teacher, the homeroom teacher, the principal). In a university install every request here answers 404 "Not Available".
/// </summary>
[ApiController]
[Route("api/results")]
[Authorize]
public class ResultsController : SmsControllerBase
{
    /// <summary>Teachers (checked per class), school leaders and the registrar.</summary>
    private const string Readers = "Teacher,SuperAdmin,Dean,DepartmentHead,AcademicVP,Registrar";
    private const string Teachers = "Teacher,SuperAdmin";
    private const string Principal = "Dean,SuperAdmin";
    private const string Leaders = "Dean,DepartmentHead,AcademicVP,Registrar,SuperAdmin";

    private readonly IMediator _mediator;
    public ResultsController(IMediator mediator) => _mediator = mediator;

    // ----- Marks (the subject's teacher) -----

    [HttpGet("sections/{sectionId:guid}/marks")]
    [Authorize(Roles = Readers)]
    public async Task<ActionResult<MarksheetDto>> Marksheet(Guid sectionId) => Ok(await _mediator.Send(new GetMarksheetQuery(sectionId)));

    public record SetAssessmentsRequest(List<AssessmentInput> Components);

    [HttpPut("sections/{sectionId:guid}/assessments")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<List<AssessmentComponentDto>>> SetAssessments(Guid sectionId, [FromBody] SetAssessmentsRequest body) =>
        Ok(await _mediator.Send(new SetAssessmentsCommand(sectionId, body.Components ?? new())));

    public record SaveMarksRequest(List<MarkInput>? Marks, List<DescriptorInput>? Descriptors);

    [HttpPut("sections/{sectionId:guid}/marks")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<int>> SaveMarks(Guid sectionId, [FromBody] SaveMarksRequest body) =>
        Ok(await _mediator.Send(new SaveMarksCommand(sectionId, body.Marks, body.Descriptors)));

    [HttpPost("sections/{sectionId:guid}/submit")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<int>> SubmitMarks(Guid sectionId) => Ok(await _mediator.Send(new SubmitMarksCommand(sectionId)));

    public record MarkChangeRequest(List<MarkChangeInput>? Marks, SMS.Domain.Entities.Academics.DescriptiveResult? Descriptor, string Justification);

    [HttpPost("marks/{gradeRecordId:guid}/request-change")]
    [Authorize(Roles = "Teacher")]
    public async Task<ActionResult<Guid>> RequestChange(Guid gradeRecordId, [FromBody] MarkChangeRequest body) =>
        Ok(await _mediator.Send(new RequestMarkChangeCommand(gradeRecordId, body.Marks, body.Descriptor, body.Justification ?? "")));

    // ----- Semester results (homeroom teacher, then the principal) -----

    [HttpGet("classes/{classGroupId:guid}/semesters")]
    [Authorize(Roles = Readers)]
    public async Task<ActionResult<List<ResultSemesterDto>>> Semesters(Guid classGroupId) => Ok(await _mediator.Send(new GetResultSemestersQuery(classGroupId)));

    [HttpGet("classes/{classGroupId:guid}/semesters/{semesterId:guid}")]
    [Authorize(Roles = Readers)]
    public async Task<ActionResult<ClassResultsDto>> ClassResults(Guid classGroupId, Guid semesterId) =>
        Ok(await _mediator.Send(new GetClassResultsQuery(classGroupId, semesterId)));

    public record ConductRequest(List<ConductInput> Pupils);

    [HttpPut("classes/{classGroupId:guid}/semesters/{semesterId:guid}/conduct")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<int>> SaveConduct(Guid classGroupId, Guid semesterId, [FromBody] ConductRequest body) =>
        Ok(await _mediator.Send(new SaveConductCommand(classGroupId, semesterId, body.Pupils ?? new())));

    [HttpPost("classes/{classGroupId:guid}/semesters/{semesterId:guid}/submit")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<bool>> SubmitResults(Guid classGroupId, Guid semesterId) =>
        Ok(await _mediator.Send(new SubmitClassResultsCommand(classGroupId, semesterId)));

    public record NoteRequest(string Note);

    [HttpPost("classes/{classGroupId:guid}/semesters/{semesterId:guid}/return")]
    [Authorize(Roles = Principal)]
    public async Task<ActionResult<bool>> ReturnResults(Guid classGroupId, Guid semesterId, [FromBody] NoteRequest body) =>
        Ok(await _mediator.Send(new ReturnClassResultsCommand(classGroupId, semesterId, body.Note ?? "")));

    [HttpPost("classes/{classGroupId:guid}/semesters/{semesterId:guid}/approve")]
    [Authorize(Roles = Principal)]
    public async Task<ActionResult<int>> ApproveResults(Guid classGroupId, Guid semesterId) =>
        Ok(await _mediator.Send(new ApproveClassResultsCommand(classGroupId, semesterId)));

    [HttpGet("pending")]
    [Authorize(Roles = Leaders)]
    public async Task<ActionResult<List<PendingResultSheetDto>>> Pending() => Ok(await _mediator.Send(new GetPendingResultSheetsQuery()));

    // ----- Promotion -----

    [HttpGet("classes/{classGroupId:guid}/promotion")]
    [Authorize(Roles = Readers)]
    public async Task<ActionResult<PromotionListDto>> Promotion(Guid classGroupId) => Ok(await _mediator.Send(new GetPromotionListQuery(classGroupId)));

    public record PromotionRequest(List<PromotionDecisionInput> Pupils);

    [HttpPut("classes/{classGroupId:guid}/promotion")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<int>> SavePromotion(Guid classGroupId, [FromBody] PromotionRequest body) =>
        Ok(await _mediator.Send(new SavePromotionDecisionsCommand(classGroupId, body.Pupils ?? new())));

    [HttpPost("classes/{classGroupId:guid}/promotion/submit")]
    [Authorize(Roles = Teachers)]
    public async Task<ActionResult<bool>> SubmitPromotion(Guid classGroupId) => Ok(await _mediator.Send(new SubmitPromotionCommand(classGroupId)));

    [HttpPost("classes/{classGroupId:guid}/promotion/return")]
    [Authorize(Roles = Principal)]
    public async Task<ActionResult<bool>> ReturnPromotion(Guid classGroupId, [FromBody] NoteRequest body) =>
        Ok(await _mediator.Send(new ReturnPromotionCommand(classGroupId, body.Note ?? "")));

    [HttpPost("classes/{classGroupId:guid}/promotion/approve")]
    [Authorize(Roles = Principal)]
    public async Task<ActionResult<PromotionOutcomeDto>> ApprovePromotion(Guid classGroupId) => Ok(await _mediator.Send(new ApprovePromotionCommand(classGroupId)));

    // ----- Report cards (staff view; pupils and guardians use their own portals' routes) -----

    [HttpGet("students/{studentId:guid}/report-cards")]
    [Authorize(Roles = Readers)]
    public async Task<ActionResult<ReportCardListDto>> ReportCards(Guid studentId) => Ok(await _mediator.Send(new ListReportCardsQuery(studentId)));

    [HttpGet("students/{studentId:guid}/report-cards/{semesterId:guid}")]
    [Authorize(Roles = Readers)]
    public async Task<ActionResult<ReportCardDto>> ReportCard(Guid studentId, Guid semesterId) => Ok(await _mediator.Send(new GetReportCardQuery(studentId, semesterId)));
}
