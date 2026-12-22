using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.Classes;
using SMS.Domain.Enums;

namespace SMS.API.Controllers;

/// <summary>
/// K-12 classes: school years, each grade's subjects, classes, placing pupils and the daily register.
/// In a university install every request here answers 404 "Not Available".
/// </summary>
[ApiController]
[Route("api/classes")]
[Authorize]
public class ClassesController : SmsControllerBase
{
    /// <summary>The registrar sets up the school; the principal, vice principal and director may look.</summary>
    private const string Office = "Registrar,SuperAdmin";
    private const string OfficeAndLeaders = "Registrar,SuperAdmin,Dean,DepartmentHead,AcademicVP";
    /// <summary>The register: homeroom teachers take it (checked per class), leaders and the registrar may look.</summary>
    private const string RegisterReaders = "Teacher,SuperAdmin,Dean,DepartmentHead,AcademicVP,Registrar";

    private readonly IMediator _mediator;
    public ClassesController(IMediator mediator) => _mediator = mediator;

    // ----- School years -----

    [HttpGet("years")]
    [Authorize(Roles = OfficeAndLeaders)]
    public async Task<ActionResult<List<SchoolYearDto>>> GetYears() => Ok(await _mediator.Send(new GetSchoolYearsQuery()));

    [HttpPost("years")]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<Guid>> SetUpYear([FromBody] SetUpSchoolYearCommand body) => Ok(await _mediator.Send(body));

    [HttpPost("semesters/{semesterId:guid}/make-current")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> MakeCurrent(Guid semesterId)
    {
        await _mediator.Send(new SetCurrentSemesterCommand(semesterId));
        return NoContent();
    }

    // ----- Grades and subjects -----

    [HttpGet("grades")]
    [Authorize(Roles = OfficeAndLeaders)]
    public async Task<ActionResult<List<GradeLevelDto>>> GetGrades() => Ok(await _mediator.Send(new GetGradeLevelsQuery()));

    [HttpPost("grades")]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<int>> SetUpGrades([FromBody] SetUpGradesCommand body) => Ok(await _mediator.Send(body));

    public record AddSubjectRequest(string Code, string Title, int PeriodsPerWeek);
    public record UpdateSubjectRequest(string Title, int PeriodsPerWeek);

    [HttpPost("grades/{programId:guid}/subjects")]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<GradeSubjectDto>> AddSubject(Guid programId, [FromBody] AddSubjectRequest body) =>
        Ok(await _mediator.Send(new AddGradeSubjectCommand(programId, body.Code, body.Title, body.PeriodsPerWeek)));

    [HttpPut("subjects/{gradeSubjectId:guid}")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> UpdateSubject(Guid gradeSubjectId, [FromBody] UpdateSubjectRequest body)
    {
        await _mediator.Send(new UpdateGradeSubjectCommand(gradeSubjectId, body.Title, body.PeriodsPerWeek));
        return NoContent();
    }

    [HttpDelete("subjects/{gradeSubjectId:guid}")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> RemoveSubject(Guid gradeSubjectId)
    {
        await _mediator.Send(new RemoveGradeSubjectCommand(gradeSubjectId));
        return NoContent();
    }

    // ----- Classes -----

    [HttpGet]
    [Authorize(Roles = OfficeAndLeaders)]
    public async Task<ActionResult<List<ClassGroupSummaryDto>>> GetClasses([FromQuery] Guid? yearId) =>
        Ok(await _mediator.Send(new GetClassGroupsQuery(yearId)));

    [HttpGet("{classGroupId:guid}")]
    [Authorize(Roles = OfficeAndLeaders)]
    public async Task<ActionResult<ClassGroupDetailDto>> GetClass(Guid classGroupId) =>
        Ok(await _mediator.Send(new GetClassGroupQuery(classGroupId)));

    [HttpPost]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<Guid>> CreateClass([FromBody] CreateClassGroupCommand body) => Ok(await _mediator.Send(body));

    public record UpdateClassRequest(string RoomNumber, int Capacity, Guid? HomeroomTeacherUserId);

    [HttpPut("{classGroupId:guid}")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> UpdateClass(Guid classGroupId, [FromBody] UpdateClassRequest body)
    {
        await _mediator.Send(new UpdateClassGroupCommand(classGroupId, body.RoomNumber, body.Capacity, body.HomeroomTeacherUserId));
        return NoContent();
    }

    [HttpDelete("{classGroupId:guid}")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> DeleteClass(Guid classGroupId)
    {
        await _mediator.Send(new DeleteClassGroupCommand(classGroupId));
        return NoContent();
    }

    public record UpdateSubjectClassRequest(Guid? TeacherUserId, ScheduleDays ScheduleDays, TimeOnly StartTime, TimeOnly EndTime);

    [HttpPut("{classGroupId:guid}/subjects/{courseId:guid}")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> UpdateSubjectClass(Guid classGroupId, Guid courseId, [FromBody] UpdateSubjectClassRequest body)
    {
        await _mediator.Send(new UpdateSubjectClassCommand(classGroupId, courseId, body.TeacherUserId, body.ScheduleDays, body.StartTime, body.EndTime));
        return NoContent();
    }

    [HttpGet("{classGroupId:guid}/unplaced-pupils")]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<List<UnplacedPupilDto>>> GetUnplaced(Guid classGroupId) =>
        Ok(await _mediator.Send(new GetUnplacedPupilsQuery(classGroupId)));

    public record PlacePupilsRequest(List<Guid> StudentIds);
    public record RemovePupilRequest(string Reason);

    [HttpPost("{classGroupId:guid}/pupils")]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<PlacementResultDto>> PlacePupils(Guid classGroupId, [FromBody] PlacePupilsRequest body) =>
        Ok(await _mediator.Send(new PlacePupilsCommand(classGroupId, body.StudentIds ?? new())));

    [HttpPost("{classGroupId:guid}/pupils/{studentId:guid}/remove")]
    [Authorize(Roles = Office)]
    public async Task<IActionResult> RemovePupil(Guid classGroupId, Guid studentId, [FromBody] RemovePupilRequest body)
    {
        await _mediator.Send(new RemovePupilFromClassCommand(classGroupId, studentId, body.Reason));
        return NoContent();
    }

    [HttpGet("teachers")]
    [Authorize(Roles = Office)]
    public async Task<ActionResult<List<TeacherLookupDto>>> GetTeachers() => Ok(await _mediator.Send(new GetTeacherLookupQuery()));

    // ----- Daily register -----

    [HttpGet("homeroom")]
    [Authorize(Roles = "Teacher,SuperAdmin")]
    public async Task<ActionResult<List<HomeroomClassDto>>> GetMyHomeroomClasses() => Ok(await _mediator.Send(new GetHomeroomClassesQuery()));

    [HttpGet("{classGroupId:guid}/register")]
    [Authorize(Roles = RegisterReaders)]
    public async Task<ActionResult<DailyRegisterDto>> GetRegister(Guid classGroupId, [FromQuery] DateOnly? date) =>
        Ok(await _mediator.Send(new GetDailyRegisterQuery(classGroupId, date ?? DateOnly.FromDateTime(DateTime.UtcNow))));

    public record SaveRegisterRequest(List<DailyMarkDto> Marks);

    [HttpPut("{classGroupId:guid}/register")]
    [Authorize(Roles = "Teacher,SuperAdmin")]
    public async Task<ActionResult<int>> SaveRegister(Guid classGroupId, [FromQuery] DateOnly date, [FromBody] SaveRegisterRequest body) =>
        Ok(await _mediator.Send(new SaveDailyRegisterCommand(classGroupId, date, body.Marks ?? new())));
}
