using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Classes;
using SMS.Application.Features.Documents;
using SMS.Application.Features.Guardians;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Institution;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.SchoolResults;

// K-12 phase C, part 2: semester results, report cards and promotion.
// - The homeroom teacher adds conduct and a comment for each pupil and sends the class's results to the principal. The system
//   works out each pupil's average, rank in class and days absent (from the daily register).
// - The principal approves them (or sends them back). Approval posts the marks and makes the report cards visible to pupils and
//   guardians (unless the school holds report cards while fees are unpaid).
// - After the year's semesters are approved, the homeroom teacher reviews the promotion list the system proposes from the year
//   average and the pass mark; the principal's approval moves the pupils to the next grade (or marks Grade 12 as completed).
// Every request here is refused in a university (InstitutionFeature.ReportCards).

// ---------- DTOs ----------

public record ClassResultSubjectDto(Guid CourseId, string Code, string Title, Guid SectionId, string? TeacherName, bool Submitted);
public record ClassResultPupilDto(
    Guid StudentId, string StudentIdNumber, string Name, List<decimal?> Marks, List<DescriptiveResult?> Descriptors,
    decimal? Average, int? Rank, int DaysAbsent, ConductGrade? Conduct, string? Comment);
public record ClassResultsDto(
    Guid ClassGroupId, string ClassName, Guid SemesterId, string SemesterName, bool IsKindergarten, bool ShowRank,
    ResultSheetStatus Status, string? ReturnNote, DateTime? SubmittedAtUtc, DateTime? ApprovedAtUtc, bool CanEdit, bool CanApprove,
    List<ClassResultSubjectDto> Subjects, List<ClassResultPupilDto> Pupils, List<string> Missing);
public record ResultSemesterDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, bool IsCurrent, ResultSheetStatus Status, bool HasSubjects);
public record ConductInput(Guid StudentId, ConductGrade? Conduct, string? Comment);
public record PendingResultSheetDto(Guid ClassGroupId, string ClassName, ResultSheetKind Kind, Guid? SemesterId, string Period, DateTime? SubmittedAtUtc, string? SubmittedBy);

public record ReportCardSubjectDto(string Code, string Title, decimal? Mark, DescriptiveResult? Descriptor, string? TeacherName);
public record ReportCardDto(
    string SchoolName, Guid StudentId, string StudentName, string StudentIdNumber, string GradeName, string ClassName, string YearName,
    string SemesterName, bool IsKindergarten, List<ReportCardSubjectDto> Subjects, decimal? Average, int? Rank, int? RankedOutOf,
    int DaysAbsent, ConductGrade? Conduct, string? Comment, string? HomeroomTeacherName, string ApprovedOn, string IssuedOn,
    string VerificationCode, decimal? YearAverage, PromotionDecision? YearDecision, string? NextGradeName);
public record ReportCardSummaryDto(Guid SemesterId, string SemesterName, string YearName, string ClassName, decimal? Average, DateTime ApprovedAtUtc);
public record ReportCardListDto(bool IsHeld, string? HeldMessage, List<ReportCardSummaryDto> Cards);

public record PromotionPupilDto(
    Guid StudentId, string StudentIdNumber, string Name, List<decimal?> SemesterAverages, decimal? YearAverage,
    PromotionDecision Proposed, PromotionDecision Decision, string? Note);
public record PromotionListDto(
    Guid ClassGroupId, string ClassName, string YearName, int GradeOrder, bool IsFinalGrade, string? NextGradeName, decimal PassMark,
    ResultSheetStatus Status, string? ReturnNote, DateTime? ApprovedAtUtc, bool CanEdit, bool CanApprove, List<string> SemesterNames,
    List<string> Missing, List<PromotionPupilDto> Pupils);
public record PromotionDecisionInput(Guid StudentId, PromotionDecision Decision, string? Note);
public record PromotionOutcomeDto(int Promoted, int Repeats, int Completed);

// ---------- Requests ----------

/// <summary>The semesters of the class's school year, with the state of the class's results in each.</summary>
[RequiresFeature(InstitutionFeature.ReportCards)]
public record GetResultSemestersQuery(Guid ClassGroupId) : IRequest<List<ResultSemesterDto>>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record GetClassResultsQuery(Guid ClassGroupId, Guid SemesterId) : IRequest<ClassResultsDto>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SaveConductCommand(Guid ClassGroupId, Guid SemesterId, List<ConductInput> Pupils) : IRequest<int>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SubmitClassResultsCommand(Guid ClassGroupId, Guid SemesterId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record ReturnClassResultsCommand(Guid ClassGroupId, Guid SemesterId, string Note) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record ApproveClassResultsCommand(Guid ClassGroupId, Guid SemesterId) : IRequest<int>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record GetPendingResultSheetsQuery : IRequest<List<PendingResultSheetDto>>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record ListReportCardsQuery(Guid StudentId) : IRequest<ReportCardListDto>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record GetReportCardQuery(Guid StudentId, Guid SemesterId) : IRequest<ReportCardDto>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record GetPromotionListQuery(Guid ClassGroupId) : IRequest<PromotionListDto>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SavePromotionDecisionsCommand(Guid ClassGroupId, List<PromotionDecisionInput> Pupils) : IRequest<int>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SubmitPromotionCommand(Guid ClassGroupId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record ReturnPromotionCommand(Guid ClassGroupId, string Note) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record ApprovePromotionCommand(Guid ClassGroupId) : IRequest<PromotionOutcomeDto>;

// ---------- Validators ----------

public class SaveConductValidator : AbstractValidator<SaveConductCommand>
{
    public SaveConductValidator()
    {
        RuleFor(x => x.Pupils).NotEmpty().Must(p => p.Count <= 200);
        RuleForEach(x => x.Pupils).ChildRules(p =>
        {
            p.RuleFor(i => i.Conduct).IsInEnum().When(i => i.Conduct.HasValue);
            p.RuleFor(i => i.Comment).MaximumLength(TermResult.MaxCommentLength);
        });
    }
}

public class ReturnClassResultsValidator : AbstractValidator<ReturnClassResultsCommand>
{
    public ReturnClassResultsValidator() => RuleFor(x => x.Note).NotEmpty().MaximumLength(ResultSheet.MaxNoteLength);
}

public class ReturnPromotionValidator : AbstractValidator<ReturnPromotionCommand>
{
    public ReturnPromotionValidator() => RuleFor(x => x.Note).NotEmpty().MaximumLength(ResultSheet.MaxNoteLength);
}

public class SavePromotionDecisionsValidator : AbstractValidator<SavePromotionDecisionsCommand>
{
    public SavePromotionDecisionsValidator()
    {
        RuleFor(x => x.Pupils).NotEmpty().Must(p => p.Count <= 200);
        RuleForEach(x => x.Pupils).ChildRules(p =>
        {
            p.RuleFor(i => i.Decision).IsInEnum();
            p.RuleFor(i => i.Note).MaximumLength(YearResult.MaxNoteLength);
        });
    }
}

// ---------- Working out the results ----------

public static class TermResultRules
{
    public sealed record SubjectColumn(Guid CourseId, string Code, string Title, Guid SectionId, string? TeacherName, bool Submitted);
    public sealed record PupilRow(
        Guid StudentId, Guid UserId, string StudentIdNumber, string Name, Dictionary<Guid, (decimal Mark, DescriptiveResult? Descriptor)> ByCourse,
        decimal? Average, int DaysAbsent);
    public sealed record Computed(List<SubjectColumn> Subjects, List<PupilRow> Pupils, Dictionary<Guid, int> Ranks);

    /// <summary>
    /// The class's subjects for the semester and, for each pupil still taking them, the subject marks, the average (the plain mean of
    /// the subject marks; none in kindergarten), the rank in class (ties share a rank: 1, 2, 2, 4) and the days absent from school.
    /// </summary>
    public static async Task<Computed> ComputeAsync(ISMSDbContext db, ClassGroup cls, int? gradeOrder, Semester semester, CancellationToken ct)
    {
        bool kindergarten = SchoolMarkRules.IsKindergarten(gradeOrder);
        var order = await db.GradeSubjects.AsNoTracking().Where(g => g.ProgramId == cls.ProgramId).ToDictionaryAsync(g => g.CourseId, g => g.SortOrder, ct);
        var sections = await db.CourseSections.AsNoTracking().Where(s => s.ClassGroupId == cls.Id && s.SemesterId == semester.Id)
            .Select(s => new { s.Id, s.CourseId, s.Course.Code, s.Course.Title, First = s.Instructor != null ? s.Instructor.FirstName : null, Last = s.Instructor != null ? s.Instructor.LastName : null })
            .ToListAsync(ct);
        var sectionIds = sections.Select(s => s.Id).ToList();
        var records = await db.GradeRecords.AsNoTracking()
            .Where(g => sectionIds.Contains(g.CourseSectionId) && g.Enrollment.Status != EnrollmentStatus.Dropped && g.Enrollment.Status != EnrollmentStatus.Withdrawn)
            .Select(g => new { g.StudentId, g.Student.UserId, g.Student.StudentIdNumber, g.Student.User.FirstName, g.Student.User.LastName, g.CourseSectionId, g.FinalScore, g.Descriptor, g.IsLocked })
            .ToListAsync(ct);

        var subjects = sections
            .OrderBy(s => order.GetValueOrDefault(s.CourseId, int.MaxValue)).ThenBy(s => s.Code)
            .Select(s => new SubjectColumn(s.CourseId, s.Code, s.Title, s.Id, s.First == null ? null : $"{s.First} {s.Last}".Trim(),
                records.Where(r => r.CourseSectionId == s.Id).All(r => r.IsLocked)))
            .ToList();
        var courseOfSection = sections.ToDictionary(s => s.Id, s => s.CourseId);

        var studentIds = records.Select(r => r.StudentId).Distinct().ToList();
        // Days absent count by pupil, not by class, so a pupil who moved class mid-semester is counted in full.
        var absences = await db.DailyAttendanceRecords.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId) && a.Date >= semester.StartDate && a.Date <= semester.EndDate && a.Status == AttendanceStatus.Absent)
            .GroupBy(a => a.StudentId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var pupils = records.GroupBy(r => r.StudentId).Select(g =>
        {
            var first = g.First();
            var byCourse = g.ToDictionary(r => courseOfSection[r.CourseSectionId], r => (r.FinalScore, r.Descriptor));
            decimal? average = kindergarten || byCourse.Count == 0 ? null : Math.Round(byCourse.Values.Average(v => v.FinalScore), 2);
            return new PupilRow(first.StudentId, first.UserId, first.StudentIdNumber, $"{first.FirstName} {first.LastName}".Trim(), byCourse,
                average, absences.GetValueOrDefault(first.StudentId));
        }).OrderBy(p => p.Name).ToList();

        return new Computed(subjects, pupils, RankAmong(pupils, _ => true));
    }

    /// <summary>Standard competition ranking by average: equal averages share a rank and the next rank is skipped.</summary>
    public static Dictionary<Guid, int> RankAmong(List<PupilRow> pupils, Func<PupilRow, bool> include)
    {
        var ranked = pupils.Where(p => p.Average.HasValue && include(p)).ToList();
        return ranked.ToDictionary(p => p.StudentId, p => 1 + ranked.Count(o => o.Average > p.Average));
    }

    /// <summary>After an approved mark change, the approved results of the class follow (averages and ranks among the same pupils).</summary>
    public static async Task RefreshApprovedAsync(ISMSDbContext db, Guid classGroupId, Guid semesterId, CancellationToken ct)
    {
        var cls = await db.ClassGroups.Include(c => c.Grade).FirstAsync(c => c.Id == classGroupId, ct);
        var semester = await db.Semesters.FirstAsync(s => s.Id == semesterId, ct);
        var results = await db.TermResults.Where(r => r.ClassGroupId == classGroupId && r.SemesterId == semesterId && r.ApprovedAtUtc != null).ToListAsync(ct);
        var approved = results.Select(r => r.StudentId).ToHashSet();
        var computed = await ComputeAsync(db, cls, cls.Grade.GradeOrder, semester, ct);
        var ranks = RankAmong(computed.Pupils, p => approved.Contains(p.StudentId));
        foreach (var r in results)
        {
            var row = computed.Pupils.FirstOrDefault(p => p.StudentId == r.StudentId);
            if (row == null) continue;
            r.SetFigures(classGroupId, row.Average, ranks.TryGetValue(row.StudentId, out var rank) ? rank : null, ranks.Count, row.ByCourse.Count, row.DaysAbsent);
        }
        await db.SaveChangesAsync(ct);
    }

    public static async Task<List<Guid>> PrincipalUserIdsAsync(ISMSDbContext db, CancellationToken ct) =>
        await db.UserRoles.Where(ur => ur.Role.RoleType == UserRoleType.Dean && ur.User.IsActive).Select(ur => ur.UserId).Distinct().ToListAsync(ct);

    public static async Task NotifyFamiliesAsync(ISMSDbContext db, INotifier notifier, List<(Guid StudentId, Guid UserId)> pupils, string title,
        Func<Guid, string> pupilMessage, Func<Guid, string> guardianMessage, CancellationToken ct)
    {
        var ids = pupils.Select(p => p.StudentId).ToList();
        var guardians = await db.GuardianLinks.AsNoTracking().Where(l => ids.Contains(l.StudentId) && l.IsActive)
            .Select(l => new { l.StudentId, l.GuardianUserId }).ToListAsync(ct);
        foreach (var (studentId, userId) in pupils)
        {
            notifier.Notify(userId, title, pupilMessage(studentId));
            foreach (var g in guardians.Where(g => g.StudentId == studentId)) notifier.Notify(g.GuardianUserId, title, guardianMessage(studentId));
        }
    }
}

// ---------- Semester results ----------

public class ClassResultHandlers :
    IRequestHandler<GetResultSemestersQuery, List<ResultSemesterDto>>,
    IRequestHandler<GetClassResultsQuery, ClassResultsDto>,
    IRequestHandler<SaveConductCommand, int>,
    IRequestHandler<SubmitClassResultsCommand, bool>,
    IRequestHandler<ReturnClassResultsCommand, bool>,
    IRequestHandler<ApproveClassResultsCommand, int>,
    IRequestHandler<GetPendingResultSheetsQuery, List<PendingResultSheetDto>>
{
    private readonly ISMSDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly INotifier _notifier;
    private readonly IInstitutionSettingsProvider _institution;

    public ClassResultHandlers(ISMSDbContext db, ICurrentUserService current, INotifier notifier, IInstitutionSettingsProvider institution)
    {
        _db = db;
        _current = current;
        _notifier = notifier;
        _institution = institution;
    }

    private Guid Me => _current.UserId ?? throw new ForbiddenAccessException("Sign in first.");
    private bool IsHomeroomOf(ClassGroup cls) => _current.UserId.HasValue && cls.HomeroomTeacherUserId == _current.UserId;
    private bool CanEdit(ClassGroup cls) => IsHomeroomOf(cls) || _current.IsInRole(nameof(UserRoleType.SuperAdmin));

    private async Task<(ClassGroup Cls, Semester Semester)> LoadAsync(Guid classGroupId, Guid semesterId, CancellationToken ct)
    {
        var cls = await _db.ClassGroups.Include(c => c.Grade).Include(c => c.Year).FirstOrDefaultAsync(c => c.Id == classGroupId, ct)
                  ?? throw new KeyNotFoundException("Class not found.");
        var semester = await _db.Semesters.FirstOrDefaultAsync(s => s.Id == semesterId, ct) ?? throw new KeyNotFoundException("Semester not found.");
        if (semester.AcademicCalendarYearId != cls.AcademicCalendarYearId) throw new InvalidOperationException("That semester is not in this class's school year.");
        if (!CanEdit(cls) && !SchoolResultAccess.IsLeaderOrOffice(_current)) throw new ForbiddenAccessException("You cannot see this class's results.");
        return (cls, semester);
    }

    private async Task<ResultSheet> SheetAsync(ClassGroup cls, Semester semester, CancellationToken ct)
    {
        var sheet = await _db.ResultSheets.FirstOrDefaultAsync(s => s.ClassGroupId == cls.Id && s.SemesterId == semester.Id, ct);
        if (sheet != null) return sheet;
        sheet = new ResultSheet(cls.Id, ResultSheetKind.Semester, semester.Id, cls.AcademicCalendarYearId);
        _db.ResultSheets.Add(sheet);
        return sheet;
    }

    private static List<string> MissingFor(TermResultRules.Computed computed, Dictionary<Guid, TermResult> results)
    {
        var missing = new List<string>();
        if (computed.Pupils.Count == 0) missing.Add("There are no pupils in this class's subjects this semester.");
        foreach (var s in computed.Subjects.Where(s => !s.Submitted))
            missing.Add($"{s.Title} marks are not submitted yet{(s.TeacherName == null ? " (no teacher assigned)" : $" ({s.TeacherName})")}.");
        int noConduct = computed.Pupils.Count(p => !results.TryGetValue(p.StudentId, out var r) || r.Conduct == null);
        if (noConduct > 0) missing.Add($"Conduct is not given for {noConduct} pupil{(noConduct == 1 ? "" : "s")}.");
        return missing;
    }

    public async Task<List<ResultSemesterDto>> Handle(GetResultSemestersQuery request, CancellationToken ct)
    {
        var cls = await _db.ClassGroups.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.ClassGroupId, ct) ?? throw new KeyNotFoundException("Class not found.");
        if (!CanEdit(cls) && !SchoolResultAccess.IsLeaderOrOffice(_current)) throw new ForbiddenAccessException("You cannot see this class's results.");
        var semesters = await _db.Semesters.AsNoTracking().Where(s => s.AcademicCalendarYearId == cls.AcademicCalendarYearId).OrderBy(s => s.StartDate).ToListAsync(ct);
        var sheets = await _db.ResultSheets.AsNoTracking().Where(s => s.ClassGroupId == cls.Id && s.SemesterId != null).ToDictionaryAsync(s => s.SemesterId!.Value, s => s.Status, ct);
        var taught = await _db.CourseSections.AsNoTracking().Where(s => s.ClassGroupId == cls.Id).Select(s => s.SemesterId).Distinct().ToListAsync(ct);
        return semesters.Select(s => new ResultSemesterDto(s.Id, s.Name, s.StartDate, s.EndDate, s.IsCurrent,
            sheets.TryGetValue(s.Id, out var st) ? st : ResultSheetStatus.Draft, taught.Contains(s.Id))).ToList();
    }

    public async Task<ClassResultsDto> Handle(GetClassResultsQuery request, CancellationToken ct)
    {
        var (cls, semester) = await LoadAsync(request.ClassGroupId, request.SemesterId, ct);
        var settings = await _institution.GetAsync(ct);
        var computed = await TermResultRules.ComputeAsync(_db, cls, cls.Grade.GradeOrder, semester, ct);
        var sheet = await _db.ResultSheets.AsNoTracking().FirstOrDefaultAsync(s => s.ClassGroupId == cls.Id && s.SemesterId == semester.Id, ct);
        var ids = computed.Pupils.Select(p => p.StudentId).ToList();
        var results = await _db.TermResults.AsNoTracking().Where(r => r.SemesterId == semester.Id && ids.Contains(r.StudentId)).ToDictionaryAsync(r => r.StudentId, ct);
        var status = sheet?.Status ?? ResultSheetStatus.Draft;
        bool approved = status == ResultSheetStatus.Approved;

        var pupils = computed.Pupils.Select(p =>
        {
            results.TryGetValue(p.StudentId, out var r);
            bool stored = approved && r?.ApprovedAtUtc != null; // approved figures are the ones on the report card
            return new ClassResultPupilDto(p.StudentId, p.StudentIdNumber, p.Name,
                computed.Subjects.Select(s => p.ByCourse.TryGetValue(s.CourseId, out var m) ? (decimal?)m.Mark : null).ToList(),
                computed.Subjects.Select(s => p.ByCourse.TryGetValue(s.CourseId, out var m) ? m.Descriptor : null).ToList(),
                stored ? r!.Average : p.Average,
                stored ? r!.Rank : (computed.Ranks.TryGetValue(p.StudentId, out var rank) ? rank : null),
                stored ? r!.DaysAbsent : p.DaysAbsent,
                r?.Conduct, r?.Comment);
        }).ToList();

        return new ClassResultsDto(cls.Id, ClassRules.DisplayName(cls.Grade.Name, cls.Name), semester.Id, semester.Name,
            SchoolMarkRules.IsKindergarten(cls.Grade.GradeOrder), settings.ShowClassRank, status, sheet?.ReturnNote, sheet?.SubmittedAtUtc, sheet?.ApprovedAtUtc,
            CanEdit(cls) && status == ResultSheetStatus.Draft, SchoolResultAccess.IsPrincipal(_current) && status == ResultSheetStatus.Submitted,
            computed.Subjects.Select(s => new ClassResultSubjectDto(s.CourseId, s.Code, s.Title, s.SectionId, s.TeacherName, s.Submitted)).ToList(),
            pupils, approved ? new List<string>() : MissingFor(computed, results));
    }

    public async Task<int> Handle(SaveConductCommand request, CancellationToken ct)
    {
        var (cls, semester) = await LoadAsync(request.ClassGroupId, request.SemesterId, ct);
        if (!CanEdit(cls)) throw new ForbiddenAccessException("Only the homeroom teacher can give conduct and comments.");
        var sheet = await SheetAsync(cls, semester, ct);
        if (sheet.Status != ResultSheetStatus.Draft) throw new InvalidOperationException("These results are with the principal or approved, so they can no longer change.");

        var computed = await TermResultRules.ComputeAsync(_db, cls, cls.Grade.GradeOrder, semester, ct);
        var inClass = computed.Pupils.Select(p => p.StudentId).ToHashSet();
        if (request.Pupils.Any(p => !inClass.Contains(p.StudentId))) throw new InvalidOperationException("Some of these pupils are not in this class this semester.");
        var ids = request.Pupils.Select(p => p.StudentId).ToList();
        var results = await _db.TermResults.Where(r => r.SemesterId == semester.Id && ids.Contains(r.StudentId)).ToListAsync(ct);
        foreach (var p in request.Pupils)
        {
            var r = results.FirstOrDefault(x => x.StudentId == p.StudentId);
            if (r == null) { r = new TermResult(p.StudentId, semester.Id, cls.Id); _db.TermResults.Add(r); results.Add(r); }
            r.SetConduct(cls.Id, p.Conduct, p.Comment);
        }
        await _db.SaveChangesAsync(ct);
        return request.Pupils.Count;
    }

    public async Task<bool> Handle(SubmitClassResultsCommand request, CancellationToken ct)
    {
        var (cls, semester) = await LoadAsync(request.ClassGroupId, request.SemesterId, ct);
        if (!CanEdit(cls)) throw new ForbiddenAccessException("Only the homeroom teacher can send the class's results.");
        var computed = await TermResultRules.ComputeAsync(_db, cls, cls.Grade.GradeOrder, semester, ct);
        var ids = computed.Pupils.Select(p => p.StudentId).ToList();
        var results = await _db.TermResults.Where(r => r.SemesterId == semester.Id && ids.Contains(r.StudentId)).ToDictionaryAsync(r => r.StudentId, ct);
        var missing = MissingFor(computed, results);
        if (missing.Count > 0) throw new InvalidOperationException("Not ready to send: " + string.Join(" ", missing));

        var sheet = await SheetAsync(cls, semester, ct);
        sheet.Submit(Me);
        string className = ClassRules.DisplayName(cls.Grade.Name, cls.Name);
        foreach (var principal in await TermResultRules.PrincipalUserIdsAsync(_db, ct))
            _notifier.Notify(principal, "Results waiting for approval", $"{className}: the results for {semester.Name} are ready for your approval.");
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Handle(ReturnClassResultsCommand request, CancellationToken ct)
    {
        var (cls, semester) = await LoadAsync(request.ClassGroupId, request.SemesterId, ct);
        if (!SchoolResultAccess.IsPrincipal(_current)) throw new ForbiddenAccessException("Only the principal can send results back.");
        var sheet = await _db.ResultSheets.FirstOrDefaultAsync(s => s.ClassGroupId == cls.Id && s.SemesterId == semester.Id, ct)
                    ?? throw new InvalidOperationException("These results have not been sent yet.");
        sheet.Return(Me, request.Note);
        if (cls.HomeroomTeacherUserId.HasValue)
            _notifier.Notify(cls.HomeroomTeacherUserId.Value, "Results sent back",
                $"{ClassRules.DisplayName(cls.Grade.Name, cls.Name)}, {semester.Name}: {request.Note.Trim()}");
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<int> Handle(ApproveClassResultsCommand request, CancellationToken ct)
    {
        var (cls, semester) = await LoadAsync(request.ClassGroupId, request.SemesterId, ct);
        if (!SchoolResultAccess.IsPrincipal(_current)) throw new ForbiddenAccessException("Only the principal can approve results.");
        var sheet = await _db.ResultSheets.FirstOrDefaultAsync(s => s.ClassGroupId == cls.Id && s.SemesterId == semester.Id, ct)
                    ?? throw new InvalidOperationException("The homeroom teacher has not sent these results yet.");

        var computed = await TermResultRules.ComputeAsync(_db, cls, cls.Grade.GradeOrder, semester, ct);
        var ids = computed.Pupils.Select(p => p.StudentId).ToList();
        var results = await _db.TermResults.Where(r => r.SemesterId == semester.Id && ids.Contains(r.StudentId)).ToDictionaryAsync(r => r.StudentId, ct);
        // Checked again: a pupil may have been placed in the class, or a subject reopened, since the teacher sent the results.
        var missing = MissingFor(computed, results);
        if (missing.Count > 0 && sheet.Status == ResultSheetStatus.Submitted)
            throw new InvalidOperationException("These results changed after they were sent: " + string.Join(" ", missing) + " Send them back to the homeroom teacher.");
        sheet.Approve(Me);

        var now = DateTime.UtcNow;
        foreach (var p in computed.Pupils)
        {
            var r = results[p.StudentId];
            r.SetFigures(cls.Id, p.Average, computed.Ranks.TryGetValue(p.StudentId, out var rank) ? rank : null, computed.Ranks.Count, p.ByCourse.Count, p.DaysAbsent);
            r.MarkApproved(now);
        }
        // Approval posts the marks (pupils and guardians see them). Schools have no GPA, credits or academic standing, so the
        // university posting (GradePosting.PostAsync) is not run.
        var sectionIds = computed.Subjects.Select(s => s.SectionId).ToList();
        var records = await _db.GradeRecords.Where(g => sectionIds.Contains(g.CourseSectionId) && ids.Contains(g.StudentId) && g.ApprovedByRegistrarAtUtc == null).ToListAsync(ct);
        foreach (var g in records) g.ApproveByRegistrar();
        await _db.SaveChangesAsync(ct);

        var settings = await _institution.GetAsync(ct);
        var held = settings.HoldReportCardForUnpaidFees
            ? (await _db.Students.AsNoTracking().Where(s => ids.Contains(s.Id) && s.HasActiveFinancialHold).Select(s => s.Id).ToListAsync(ct)).ToHashSet()
            : new HashSet<Guid>();
        string tail(Guid id) => held.Contains(id) ? " It will be available once the school fees are paid." : " You can view it in the portal.";
        await TermResultRules.NotifyFamiliesAsync(_db, _notifier, computed.Pupils.Select(p => (p.StudentId, p.UserId)).ToList(), "Report card ready",
            id => $"Your report card for {semester.Name} is ready.{tail(id)}",
            id => $"{computed.Pupils.First(p => p.StudentId == id).Name}'s report card for {semester.Name} is ready.{tail(id)}", ct);
        if (cls.HomeroomTeacherUserId.HasValue)
            _notifier.Notify(cls.HomeroomTeacherUserId.Value, "Results approved", $"{ClassRules.DisplayName(cls.Grade.Name, cls.Name)}: the results for {semester.Name} are approved.");
        await _db.SaveChangesAsync(ct);
        return computed.Pupils.Count;
    }

    public async Task<List<PendingResultSheetDto>> Handle(GetPendingResultSheetsQuery request, CancellationToken ct)
    {
        if (!SchoolResultAccess.IsLeaderOrOffice(_current)) throw new ForbiddenAccessException("Only school leaders can see the results waiting for approval.");
        var rows = await _db.ResultSheets.AsNoTracking().Where(s => s.Status == ResultSheetStatus.Submitted)
            .Join(_db.ClassGroups, s => s.ClassGroupId, c => c.Id, (s, c) => new { s, c.Name, GradeName = c.Grade.Name, GradeOrder = c.Grade.GradeOrder })
            .ToListAsync(ct);
        var semesterIds = rows.Where(r => r.s.SemesterId != null).Select(r => r.s.SemesterId!.Value).ToList();
        var semesters = await _db.Semesters.AsNoTracking().Where(s => semesterIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var yearIds = rows.Select(r => r.s.AcademicCalendarYearId).Distinct().ToList();
        var years = await _db.AcademicCalendarYears.AsNoTracking().Where(y => yearIds.Contains(y.Id)).ToDictionaryAsync(y => y.Id, y => y.Name, ct);
        var userIds = rows.Where(r => r.s.SubmittedByUserId != null).Select(r => r.s.SubmittedByUserId!.Value).Distinct().ToList();
        var users = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim(), ct);
        return rows.OrderBy(r => r.GradeOrder).ThenBy(r => r.Name).ThenBy(r => r.s.Kind)
            .Select(r => new PendingResultSheetDto(r.s.ClassGroupId, ClassRules.DisplayName(r.GradeName, r.Name), r.s.Kind, r.s.SemesterId,
                r.s.SemesterId != null ? semesters.GetValueOrDefault(r.s.SemesterId.Value, "") : $"Promotion {years.GetValueOrDefault(r.s.AcademicCalendarYearId, "")}",
                r.s.SubmittedAtUtc, r.s.SubmittedByUserId != null ? users.GetValueOrDefault(r.s.SubmittedByUserId.Value) : null))
            .ToList();
    }
}

// ---------- Report cards ----------

public class ReportCardHandlers :
    IRequestHandler<ListReportCardsQuery, ReportCardListDto>,
    IRequestHandler<GetReportCardQuery, ReportCardDto>
{
    public const string HeldMessage = "The report card is held until the school fees are paid. Please contact the finance office.";

    private readonly ISMSDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly IInstitutionSettingsProvider _institution;
    private readonly IDocumentSigner _signer;

    public ReportCardHandlers(ISMSDbContext db, ICurrentUserService current, IInstitutionSettingsProvider institution, IDocumentSigner signer)
    {
        _db = db;
        _current = current;
        _institution = institution;
        _signer = signer;
    }

    private bool IsFamily => _current.IsInRole(nameof(UserRoleType.Student)) || _current.IsInRole(nameof(UserRoleType.Guardian));

    /// <summary>The pupil, a linked guardian, the homeroom teacher of one of the pupil's classes, or school leaders and the registrar.</summary>
    private async Task EnsureCanSeeAsync(Guid studentId, CancellationToken ct)
    {
        if (SchoolResultAccess.IsLeaderOrOffice(_current)) return;
        if (_current.IsInRole(nameof(UserRoleType.Student)))
        {
            if (_current.StudentId != studentId) throw new ForbiddenAccessException("You can only see your own report cards.");
            return;
        }
        var me = _current.UserId ?? throw new ForbiddenAccessException("Sign in first.");
        if (_current.IsInRole(nameof(UserRoleType.Guardian)))
        {
            await GuardianAccess.EnsureLinked(_db, me, studentId, ct);
            return;
        }
        if (_current.IsInRole(nameof(UserRoleType.Teacher)) &&
            await _db.TermResults.AnyAsync(r => r.StudentId == studentId && _db.ClassGroups.Any(c => c.Id == r.ClassGroupId && c.HomeroomTeacherUserId == me), ct))
            return;
        throw new ForbiddenAccessException("You cannot see this pupil's report cards.");
    }

    public async Task<ReportCardListDto> Handle(ListReportCardsQuery request, CancellationToken ct)
    {
        await EnsureCanSeeAsync(request.StudentId, ct);
        var settings = await _institution.GetAsync(ct);
        bool hasHold = await _db.Students.AnyAsync(s => s.Id == request.StudentId && s.HasActiveFinancialHold, ct);
        bool held = settings.HoldReportCardForUnpaidFees && hasHold && IsFamily;

        var rows = await _db.TermResults.AsNoTracking().Where(r => r.StudentId == request.StudentId && r.ApprovedAtUtc != null)
            .Join(_db.Semesters, r => r.SemesterId, s => s.Id, (r, s) => new { r, s.Name, s.StartDate, YearName = s.AcademicCalendarYear.Name })
            .Join(_db.ClassGroups, x => x.r.ClassGroupId, c => c.Id, (x, c) => new { x.r, x.Name, x.StartDate, x.YearName, ClassName = c.Name, GradeName = c.Grade.Name })
            .ToListAsync(ct);
        var cards = rows.OrderByDescending(x => x.StartDate)
            // While held, the family sees which cards exist but not the results on them.
            .Select(x => new ReportCardSummaryDto(x.r.SemesterId, x.Name, x.YearName, ClassRules.DisplayName(x.GradeName, x.ClassName),
                held ? null : x.r.Average, x.r.ApprovedAtUtc!.Value))
            .ToList();
        return new ReportCardListDto(held, held ? HeldMessage : null, cards);
    }

    public async Task<ReportCardDto> Handle(GetReportCardQuery request, CancellationToken ct)
    {
        await EnsureCanSeeAsync(request.StudentId, ct);
        var settings = await _institution.GetAsync(ct);
        var student = await _db.Students.AsNoTracking().Include(s => s.User).FirstOrDefaultAsync(s => s.Id == request.StudentId, ct)
                      ?? throw new KeyNotFoundException("Pupil not found.");
        // The hold (if the school turned it on) applies to the family; school staff still see the card.
        if (IsFamily && settings.HoldReportCardForUnpaidFees && student.HasActiveFinancialHold) throw new InvalidOperationException(HeldMessage);

        var result = await _db.TermResults.AsNoTracking().FirstOrDefaultAsync(r => r.StudentId == student.Id && r.SemesterId == request.SemesterId && r.ApprovedAtUtc != null, ct)
                     ?? throw new KeyNotFoundException("There is no approved report card for this semester.");
        var semester = await _db.Semesters.AsNoTracking().Include(s => s.AcademicCalendarYear).FirstAsync(s => s.Id == result.SemesterId, ct);
        var cls = await _db.ClassGroups.AsNoTracking().Include(c => c.Grade).Include(c => c.HomeroomTeacher).FirstAsync(c => c.Id == result.ClassGroupId, ct);
        bool kindergarten = SchoolMarkRules.IsKindergarten(cls.Grade.GradeOrder);

        var order = await _db.GradeSubjects.AsNoTracking().Where(g => g.ProgramId == cls.ProgramId).ToDictionaryAsync(g => g.CourseId, g => g.SortOrder, ct);
        var subjects = await _db.GradeRecords.AsNoTracking()
            .Where(g => g.StudentId == student.Id && g.CourseSection.SemesterId == semester.Id && g.ApprovedByRegistrarAtUtc != null &&
                        g.Enrollment.Status != EnrollmentStatus.Dropped && g.Enrollment.Status != EnrollmentStatus.Withdrawn)
            .Select(g => new { g.CourseSection.CourseId, g.CourseSection.Course.Code, g.CourseSection.Course.Title, g.FinalScore, g.Descriptor,
                First = g.CourseSection.Instructor != null ? g.CourseSection.Instructor.FirstName : null, Last = g.CourseSection.Instructor != null ? g.CourseSection.Instructor.LastName : null })
            .ToListAsync(ct);
        var subjectRows = subjects.OrderBy(s => order.GetValueOrDefault(s.CourseId, int.MaxValue)).ThenBy(s => s.Code)
            .Select(s => new ReportCardSubjectDto(s.Code, s.Title, kindergarten ? null : s.FinalScore, s.Descriptor, s.First == null ? null : $"{s.First} {s.Last}".Trim()))
            .ToList();

        // The year result is shown on the card of the year's last semester once the principal has approved the promotion list.
        YearResult? year = null;
        string? nextGrade = null;
        bool lastSemester = !await _db.Semesters.AnyAsync(s => s.AcademicCalendarYearId == semester.AcademicCalendarYearId && s.StartDate > semester.StartDate, ct);
        if (lastSemester)
        {
            year = await _db.YearResults.AsNoTracking().FirstOrDefaultAsync(y => y.StudentId == student.Id && y.AcademicCalendarYearId == semester.AcademicCalendarYearId && y.ApprovedAtUtc != null, ct);
            if (year?.NextProgramId != null) nextGrade = await _db.Programs.Where(p => p.Id == year.NextProgramId).Select(p => p.Name).FirstOrDefaultAsync(ct);
        }

        bool showRank = settings.ShowClassRank && !kindergarten;
        string className = ClassRules.DisplayName(cls.Grade.Name, cls.Name);
        var approvedOn = DateOnly.FromDateTime(result.ApprovedAtUtc!.Value);
        var facts = new SortedDictionary<string, string>
        {
            ["studentId"] = student.Id.ToString(),
            ["studentNumber"] = student.StudentIdNumber,
            ["name"] = student.User.FullName,
            ["program"] = cls.Grade.Name,
            ["class"] = className,
            ["year"] = semester.AcademicCalendarYear.Name,
            ["semester"] = semester.Name,
            ["average"] = kindergarten ? "Descriptive results" : result.Average.HasValue ? SchoolMarkRules.MarkText(result.Average.Value) : "-",
            ["rank"] = showRank && result.Rank.HasValue ? $"{result.Rank} of {result.RankedOutOf}" : "-",
            ["daysAbsent"] = result.DaysAbsent.ToString(),
            ["conduct"] = result.Conduct?.ToString() ?? "-",
            ["approvedOn"] = approvedOn.ToString("yyyy-MM-dd"),
            ["yearDecision"] = year?.Decision.ToString() ?? "-",
            // Every mark is part of the facts, so a corrected mark gets a new code and the old printout no longer matches.
            ["marks"] = string.Join("; ", subjectRows.Select(s => $"{s.Code} {(kindergarten ? SchoolMarkRules.DescriptorText(s.Descriptor) : SchoolMarkRules.MarkText(s.Mark ?? 0))}")),
        };
        var (code, _) = await DocumentIssuer.IssueAsync(_db, _signer, DocumentType.ReportCard, student.Id, _current.UserId, facts, ct);
        await _db.SaveChangesAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new ReportCardDto(settings.SchoolName, student.Id, student.User.FullName, student.StudentIdNumber, cls.Grade.Name, className,
            semester.AcademicCalendarYear.Name, semester.Name, kindergarten, subjectRows,
            kindergarten ? null : result.Average, showRank ? result.Rank : null, showRank ? result.RankedOutOf : null,
            result.DaysAbsent, result.Conduct, result.Comment, cls.HomeroomTeacher?.FullName,
            EthiopianCalendar.FormatBoth(approvedOn, settings.ShowEthiopianCalendar), EthiopianCalendar.FormatBoth(today, settings.ShowEthiopianCalendar),
            code, year?.Average, year?.Decision, nextGrade);
    }
}

// ---------- Promotion ----------

public class PromotionHandlers :
    IRequestHandler<GetPromotionListQuery, PromotionListDto>,
    IRequestHandler<SavePromotionDecisionsCommand, int>,
    IRequestHandler<SubmitPromotionCommand, bool>,
    IRequestHandler<ReturnPromotionCommand, bool>,
    IRequestHandler<ApprovePromotionCommand, PromotionOutcomeDto>
{
    private readonly ISMSDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly INotifier _notifier;
    private readonly IInstitutionSettingsProvider _institution;

    public PromotionHandlers(ISMSDbContext db, ICurrentUserService current, INotifier notifier, IInstitutionSettingsProvider institution)
    {
        _db = db;
        _current = current;
        _notifier = notifier;
        _institution = institution;
    }

    private Guid Me => _current.UserId ?? throw new ForbiddenAccessException("Sign in first.");
    private bool CanEdit(ClassGroup cls) => (_current.UserId.HasValue && cls.HomeroomTeacherUserId == _current.UserId) || _current.IsInRole(nameof(UserRoleType.SuperAdmin));

    private sealed record Pupil(Guid StudentId, Guid UserId, string StudentIdNumber, string Name, List<decimal?> SemesterAverages, decimal? YearAverage, PromotionDecision Proposed);
    private sealed record State(ClassGroup Cls, List<Semester> Semesters, List<string> Missing, List<Pupil> Pupils, Program? NextGrade, decimal PassMark, ResultSheet? Sheet);

    private static bool IsFinalGrade(ClassGroup cls) => cls.Grade.GradeOrder >= InstitutionSettings.HighestGrade;

    private async Task<State> LoadAsync(Guid classGroupId, CancellationToken ct)
    {
        var cls = await _db.ClassGroups.Include(c => c.Grade).Include(c => c.Year).FirstOrDefaultAsync(c => c.Id == classGroupId, ct)
                  ?? throw new KeyNotFoundException("Class not found.");
        if (!CanEdit(cls) && !SchoolResultAccess.IsLeaderOrOffice(_current)) throw new ForbiddenAccessException("You cannot see this class's promotion list.");
        var settings = await _institution.GetAsync(ct);
        bool kindergarten = SchoolMarkRules.IsKindergarten(cls.Grade.GradeOrder);

        var semesters = await _db.Semesters.AsNoTracking().Where(s => s.AcademicCalendarYearId == cls.AcademicCalendarYearId).OrderBy(s => s.StartDate).ToListAsync(ct);
        var semesterIds = semesters.Select(s => s.Id).ToList();
        var taught = await _db.CourseSections.AsNoTracking().Where(s => s.ClassGroupId == cls.Id && semesterIds.Contains(s.SemesterId)).Select(s => s.SemesterId).Distinct().ToListAsync(ct);
        var sheets = await _db.ResultSheets.AsNoTracking().Where(s => s.ClassGroupId == cls.Id && s.Kind == ResultSheetKind.Semester).ToListAsync(ct);
        var missing = semesters.Where(s => taught.Contains(s.Id) && !sheets.Any(x => x.SemesterId == s.Id && x.Status == ResultSheetStatus.Approved))
            .Select(s => $"The results for {s.Name} are not approved yet.").ToList();

        var members = await _db.ClassGroupMembers.AsNoTracking().Where(m => m.ClassGroupId == cls.Id && m.LeftOn == null)
            .Select(m => new { m.StudentId, m.Student.UserId, m.Student.StudentIdNumber, m.Student.User.FirstName, m.Student.User.LastName })
            .ToListAsync(ct);
        if (members.Count == 0) missing.Add("There are no pupils in this class.");
        var ids = members.Select(m => m.StudentId).ToList();
        var terms = await _db.TermResults.AsNoTracking().Where(r => ids.Contains(r.StudentId) && semesterIds.Contains(r.SemesterId) && r.ApprovedAtUtc != null).ToListAsync(ct);

        var pupils = members.Select(m =>
        {
            var averages = semesters.Select(s => terms.FirstOrDefault(t => t.StudentId == m.StudentId && t.SemesterId == s.Id)?.Average).ToList();
            var known = averages.Where(a => a.HasValue).Select(a => a!.Value).ToList();
            decimal? yearAverage = kindergarten || known.Count == 0 ? null : Math.Round(known.Average(), 2);
            // The pass mark is met at exactly the mark (50 passes). Kindergarten has no marks, so the proposal is to move up.
            bool passes = kindergarten || (yearAverage.HasValue && yearAverage.Value >= settings.PromotionPassMark);
            var proposed = !passes ? PromotionDecision.Repeats : IsFinalGrade(cls) ? PromotionDecision.Completed : PromotionDecision.Promoted;
            return new Pupil(m.StudentId, m.UserId, m.StudentIdNumber, $"{m.FirstName} {m.LastName}".Trim(), averages, yearAverage, proposed);
        }).OrderBy(p => p.Name).ToList();

        var next = IsFinalGrade(cls) ? null : await _db.Programs.AsNoTracking()
            .Where(p => p.Kind == ProgramKind.GradeLevel && p.GradeOrder > cls.Grade.GradeOrder).OrderBy(p => p.GradeOrder).FirstOrDefaultAsync(ct);
        var sheet = await _db.ResultSheets.FirstOrDefaultAsync(s => s.ClassGroupId == cls.Id && s.Kind == ResultSheetKind.Year, ct);
        return new State(cls, semesters, missing, pupils, next, settings.PromotionPassMark, sheet);
    }

    private ResultSheet EnsureSheet(State state)
    {
        if (state.Sheet != null) return state.Sheet;
        var sheet = new ResultSheet(state.Cls.Id, ResultSheetKind.Year, null, state.Cls.AcademicCalendarYearId);
        _db.ResultSheets.Add(sheet);
        return sheet;
    }

    /// <summary>A year result for every pupil in the class, with the latest proposal (a decision the teacher changed is kept).</summary>
    private async Task<List<YearResult>> RefreshRowsAsync(State state, CancellationToken ct)
    {
        var ids = state.Pupils.Select(p => p.StudentId).ToList();
        var rows = await _db.YearResults.Where(y => y.AcademicCalendarYearId == state.Cls.AcademicCalendarYearId && ids.Contains(y.StudentId)).ToListAsync(ct);
        foreach (var p in state.Pupils)
        {
            var row = rows.FirstOrDefault(r => r.StudentId == p.StudentId);
            if (row == null)
            {
                row = new YearResult(p.StudentId, state.Cls.AcademicCalendarYearId, state.Cls.Id, state.Cls.ProgramId, p.YearAverage, p.Proposed);
                _db.YearResults.Add(row);
                rows.Add(row);
            }
            else if (row.ApprovedAtUtc == null) row.Refresh(state.Cls.Id, p.YearAverage, p.Proposed);
        }
        return rows;
    }

    private static void EnsureAllowed(ClassGroup cls, PromotionDecision decision)
    {
        if (IsFinalGrade(cls) && decision is PromotionDecision.Promoted or PromotionDecision.PromotedOnCondition)
            throw new InvalidOperationException("Grade 12 is the last grade: choose \"Completed\" or \"Repeats\".");
        if (!IsFinalGrade(cls) && decision == PromotionDecision.Completed)
            throw new InvalidOperationException($"Only Grade 12 pupils complete school; choose promoted or repeats for {cls.Grade.Name}.");
    }

    public async Task<PromotionListDto> Handle(GetPromotionListQuery request, CancellationToken ct)
    {
        var state = await LoadAsync(request.ClassGroupId, ct);
        var ids = state.Pupils.Select(p => p.StudentId).ToList();
        var rows = await _db.YearResults.AsNoTracking().Where(y => y.AcademicCalendarYearId == state.Cls.AcademicCalendarYearId && ids.Contains(y.StudentId)).ToListAsync(ct);
        var status = state.Sheet?.Status ?? ResultSheetStatus.Draft;
        var cls = state.Cls;
        return new PromotionListDto(cls.Id, ClassRules.DisplayName(cls.Grade.Name, cls.Name), cls.Year.Name, cls.Grade.GradeOrder ?? 0, IsFinalGrade(cls),
            state.NextGrade?.Name, state.PassMark, status, state.Sheet?.ReturnNote, state.Sheet?.ApprovedAtUtc,
            CanEdit(cls) && status == ResultSheetStatus.Draft, SchoolResultAccess.IsPrincipal(_current) && status == ResultSheetStatus.Submitted,
            state.Semesters.Select(s => s.Name).ToList(), status == ResultSheetStatus.Approved ? new List<string>() : state.Missing,
            state.Pupils.Select(p =>
            {
                var row = rows.FirstOrDefault(r => r.StudentId == p.StudentId);
                bool kept = row != null && (row.ApprovedAtUtc != null || row.Decision != row.ProposedDecision);
                return new PromotionPupilDto(p.StudentId, p.StudentIdNumber, p.Name, p.SemesterAverages, row?.ApprovedAtUtc != null ? row.Average : p.YearAverage,
                    row?.ApprovedAtUtc != null ? row.ProposedDecision : p.Proposed, kept ? row!.Decision : p.Proposed, row?.Note);
            }).ToList());
    }

    public async Task<int> Handle(SavePromotionDecisionsCommand request, CancellationToken ct)
    {
        var state = await LoadAsync(request.ClassGroupId, ct);
        if (!CanEdit(state.Cls)) throw new ForbiddenAccessException("Only the homeroom teacher can review the promotion list.");
        if ((state.Sheet?.Status ?? ResultSheetStatus.Draft) != ResultSheetStatus.Draft) throw new InvalidOperationException("The promotion list is with the principal or approved.");
        var inClass = state.Pupils.Select(p => p.StudentId).ToHashSet();
        if (request.Pupils.Any(p => !inClass.Contains(p.StudentId))) throw new InvalidOperationException("Some of these pupils are not in this class.");
        foreach (var p in request.Pupils) EnsureAllowed(state.Cls, p.Decision);

        var rows = await RefreshRowsAsync(state, ct);
        foreach (var p in request.Pupils) rows.First(r => r.StudentId == p.StudentId).Decide(p.Decision, p.Note);
        await _db.SaveChangesAsync(ct);
        return request.Pupils.Count;
    }

    public async Task<bool> Handle(SubmitPromotionCommand request, CancellationToken ct)
    {
        var state = await LoadAsync(request.ClassGroupId, ct);
        if (!CanEdit(state.Cls)) throw new ForbiddenAccessException("Only the homeroom teacher can send the promotion list.");
        if (state.Missing.Count > 0) throw new InvalidOperationException("Not ready to send: " + string.Join(" ", state.Missing));
        await RefreshRowsAsync(state, ct);
        EnsureSheet(state).Submit(Me);
        string className = ClassRules.DisplayName(state.Cls.Grade.Name, state.Cls.Name);
        foreach (var principal in await TermResultRules.PrincipalUserIdsAsync(_db, ct))
            _notifier.Notify(principal, "Promotion list waiting for approval", $"{className}: the promotion list for {state.Cls.Year.Name} is ready for your approval.");
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Handle(ReturnPromotionCommand request, CancellationToken ct)
    {
        var state = await LoadAsync(request.ClassGroupId, ct);
        if (!SchoolResultAccess.IsPrincipal(_current)) throw new ForbiddenAccessException("Only the principal can send the promotion list back.");
        var sheet = state.Sheet ?? throw new InvalidOperationException("The promotion list has not been sent yet.");
        sheet.Return(Me, request.Note);
        if (state.Cls.HomeroomTeacherUserId.HasValue)
            _notifier.Notify(state.Cls.HomeroomTeacherUserId.Value, "Promotion list sent back", $"{ClassRules.DisplayName(state.Cls.Grade.Name, state.Cls.Name)}: {request.Note.Trim()}");
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PromotionOutcomeDto> Handle(ApprovePromotionCommand request, CancellationToken ct)
    {
        var state = await LoadAsync(request.ClassGroupId, ct);
        if (!SchoolResultAccess.IsPrincipal(_current)) throw new ForbiddenAccessException("Only the principal can approve the promotion list.");
        var sheet = state.Sheet ?? throw new InvalidOperationException("The homeroom teacher has not sent the promotion list yet.");
        if (sheet.Status == ResultSheetStatus.Approved) throw new InvalidOperationException("This promotion list is already approved.");

        var ids = state.Pupils.Select(p => p.StudentId).ToList();
        var rows = await _db.YearResults.Where(y => y.AcademicCalendarYearId == state.Cls.AcademicCalendarYearId && ids.Contains(y.StudentId)).ToListAsync(ct);
        var notListed = state.Pupils.Where(p => rows.All(r => r.StudentId != p.StudentId)).Select(p => p.Name).ToList();
        if (notListed.Count > 0)
            throw new InvalidOperationException($"Pupils joined the class after the list was sent ({string.Join(", ", notListed)}). Send it back to the homeroom teacher.");
        foreach (var r in rows) EnsureAllowed(state.Cls, r.Decision);
        bool anyPromoted = rows.Any(r => r.Decision is PromotionDecision.Promoted or PromotionDecision.PromotedOnCondition);
        if (anyPromoted && state.NextGrade == null)
            throw new InvalidOperationException($"There is no grade after {state.Cls.Grade.Name} yet. Set up the next grade in Classes first.");

        sheet.Approve(Me);
        var now = DateTime.UtcNow;
        var students = await _db.Students.Where(s => ids.Contains(s.Id)).ToListAsync(ct);
        int promoted = 0, repeats = 0, completed = 0;
        foreach (var r in rows)
        {
            var student = students.First(s => s.Id == r.StudentId);
            switch (r.Decision)
            {
                case PromotionDecision.Promoted or PromotionDecision.PromotedOnCondition:
                    // The pupil moves to the next grade now; the registrar places them in a class of that grade for the new year.
                    student.MoveToGrade(state.NextGrade!.Id);
                    r.MarkApplied(now, state.NextGrade.Id);
                    promoted++;
                    break;
                case PromotionDecision.Completed:
                    student.Graduate(state.Cls.Year.EndDate);
                    r.MarkApplied(now, null);
                    completed++;
                    break;
                default:
                    r.MarkApplied(now, null);
                    repeats++;
                    break;
            }
        }
        await _db.SaveChangesAsync(ct);

        string Outcome(Guid id)
        {
            var r = rows.First(x => x.StudentId == id);
            return r.Decision switch
            {
                PromotionDecision.Promoted => $"promoted to {state.NextGrade!.Name}",
                PromotionDecision.PromotedOnCondition => $"promoted to {state.NextGrade!.Name} on condition",
                PromotionDecision.Completed => "completed school",
                _ => $"will repeat {state.Cls.Grade.Name}",
            };
        }
        await TermResultRules.NotifyFamiliesAsync(_db, _notifier, state.Pupils.Select(p => (p.StudentId, p.UserId)).ToList(), "Year result",
            id => $"Your result for {state.Cls.Year.Name}: {Outcome(id)}.",
            id => $"{state.Pupils.First(p => p.StudentId == id).Name}'s result for {state.Cls.Year.Name}: {Outcome(id)}.", ct);
        if (state.Cls.HomeroomTeacherUserId.HasValue)
            _notifier.Notify(state.Cls.HomeroomTeacherUserId.Value, "Promotion list approved", $"{ClassRules.DisplayName(state.Cls.Grade.Name, state.Cls.Name)}: the promotion list is approved.");
        await _db.SaveChangesAsync(ct);
        return new PromotionOutcomeDto(promoted, repeats, completed);
    }
}
