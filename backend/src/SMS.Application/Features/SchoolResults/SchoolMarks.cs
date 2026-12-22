using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Enums;

namespace SMS.Application.Features.SchoolResults;

// K-12 phase C, part 1: marks. Each subject's mark is out of 100, made of the assessments set for the subject in the semester
// (the school template, which a teacher can change before marks are entered). Kindergarten gets a description per learning area
// instead. Submitting locks the marks; a change after that goes through the registrar's mark-change approval.
// Every request here is refused in a university (InstitutionFeature.ReportCards).

// ---------- DTOs ----------

public record AssessmentComponentDto(Guid Id, string Name, decimal MaxScore, int SortOrder);
public record MarksheetPupilDto(
    Guid GradeRecordId, Guid StudentId, string StudentIdNumber, string Name, Dictionary<Guid, decimal> Scores, decimal Total,
    DescriptiveResult? Descriptor, bool IsComplete, bool IsLocked, bool HasPendingChange);
public record MarksheetDto(
    Guid SectionId, string Code, string Title, string ClassName, Guid SemesterId, string SemesterName, bool IsKindergarten,
    bool IsSubmitted, bool CanEdit, bool CanChangeAssessments, List<AssessmentComponentDto> Components, List<MarksheetPupilDto> Pupils);
public record AssessmentInput(string Name, decimal MaxScore);
public record MarkInput(Guid GradeRecordId, Guid ComponentId, decimal? Score);
public record DescriptorInput(Guid GradeRecordId, DescriptiveResult? Descriptor);
public record MarkChangeInput(Guid ComponentId, decimal Score);

// ---------- Requests ----------

[RequiresFeature(InstitutionFeature.ReportCards)]
public record GetMarksheetQuery(Guid SectionId) : IRequest<MarksheetDto>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SetAssessmentsCommand(Guid SectionId, List<AssessmentInput> Components) : IRequest<List<AssessmentComponentDto>>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SaveMarksCommand(Guid SectionId, List<MarkInput>? Marks, List<DescriptorInput>? Descriptors) : IRequest<int>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record SubmitMarksCommand(Guid SectionId) : IRequest<int>;

[RequiresFeature(InstitutionFeature.ReportCards)]
public record RequestMarkChangeCommand(Guid GradeRecordId, List<MarkChangeInput>? Marks, DescriptiveResult? Descriptor, string Justification) : IRequest<Guid>;

// ---------- Validators ----------

public class SetAssessmentsValidator : AbstractValidator<SetAssessmentsCommand>
{
    public SetAssessmentsValidator()
    {
        RuleFor(x => x.Components).NotEmpty().WithMessage("Add at least one assessment.")
            .Must(c => c.Count <= AssessmentComponent.MaxComponents).WithMessage($"A subject can have at most {AssessmentComponent.MaxComponents} assessments.")
            .Must(c => c.Select(a => (a.Name ?? "").Trim().ToLowerInvariant()).Distinct().Count() == c.Count).WithMessage("Each assessment needs a different name.")
            .Must(c => c.Sum(a => a.MaxScore) == 100m).WithMessage("The assessments must add up to 100.");
        RuleForEach(x => x.Components).ChildRules(a =>
        {
            a.RuleFor(c => c.Name).NotEmpty().MaximumLength(AssessmentComponent.MaxNameLength);
            a.RuleFor(c => c.MaxScore).GreaterThan(0).LessThanOrEqualTo(100);
        });
    }
}

public class SaveMarksValidator : AbstractValidator<SaveMarksCommand>
{
    public SaveMarksValidator()
    {
        RuleFor(x => x).Must(x => (x.Marks?.Count ?? 0) + (x.Descriptors?.Count ?? 0) > 0).WithMessage("There are no marks to save.");
        RuleFor(x => x.Marks).Must(m => m == null || m.Count <= 5000);
        RuleForEach(x => x.Marks).ChildRules(m => m.RuleFor(i => i.Score).GreaterThanOrEqualTo(0).When(i => i.Score.HasValue));
        RuleForEach(x => x.Descriptors).ChildRules(d => d.RuleFor(i => i.Descriptor).IsInEnum().When(i => i.Descriptor.HasValue));
    }
}

public class RequestMarkChangeValidator : AbstractValidator<RequestMarkChangeCommand>
{
    public RequestMarkChangeValidator()
    {
        RuleFor(x => x.Justification).NotEmpty().MaximumLength(1000);
        RuleFor(x => x).Must(x => (x.Marks?.Count ?? 0) > 0 || x.Descriptor.HasValue).WithMessage("Give the corrected marks.");
        RuleForEach(x => x.Marks).ChildRules(m => m.RuleFor(i => i.Score).GreaterThanOrEqualTo(0));
        RuleFor(x => x.Descriptor).IsInEnum().When(x => x.Descriptor.HasValue);
    }
}

// ---------- Shared rules ----------

public static class SchoolMarkRules
{
    public static bool IsKindergarten(int? gradeOrder) => gradeOrder is <= 0;

    public static string DescriptorText(DescriptiveResult? d) => d switch
    {
        DescriptiveResult.Excellent => "Excellent",
        DescriptiveResult.VeryGood => "Very good",
        DescriptiveResult.Good => "Good",
        DescriptiveResult.NeedsImprovement => "Needs improvement",
        _ => "-",
    };

    public static string MarkText(decimal mark) => mark.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The subject's assessments for the semester, made from the school template the first time anyone opens them.</summary>
    public static async Task<List<AssessmentComponent>> EnsureAssessmentsAsync(ISMSDbContext db, Guid courseId, Guid semesterId, CancellationToken ct)
    {
        var list = await db.AssessmentComponents.Where(c => c.CourseId == courseId && c.SemesterId == semesterId).OrderBy(c => c.SortOrder).ToListAsync(ct);
        if (list.Count > 0) return list;
        int i = 0;
        foreach (var (name, max) in AssessmentComponent.DefaultTemplate)
        {
            var c = new AssessmentComponent(courseId, semesterId, name, max, i++);
            db.AssessmentComponents.Add(c);
            list.Add(c);
        }
        await db.SaveChangesAsync(ct);
        return list;
    }

    /// <summary>Records of pupils still taking the subject class (not removed from it).</summary>
    public static IQueryable<GradeRecord> ActiveRecords(ISMSDbContext db, Guid sectionId) =>
        db.GradeRecords.Where(g => g.CourseSectionId == sectionId &&
                                   g.Enrollment.Status != EnrollmentStatus.Dropped && g.Enrollment.Status != EnrollmentStatus.Withdrawn);

    public sealed record ProposedMarks(Dictionary<Guid, decimal>? Scores, DescriptiveResult? Descriptor);

    /// <summary>Applies an approved mark change: the proposed assessment marks replace the old ones and the subject total follows.</summary>
    public static async Task ApplyMarkChangeAsync(ISMSDbContext db, GradeRecord record, string proposedJson, Guid? reviewerId, CancellationToken ct)
    {
        var proposed = JsonSerializer.Deserialize<ProposedMarks>(proposedJson) ?? new ProposedMarks(null, null);
        if (proposed.Scores is { Count: > 0 })
        {
            var ids = proposed.Scores.Keys.ToList();
            var components = await db.AssessmentComponents.Where(c => ids.Contains(c.Id)).ToListAsync(ct);
            var existing = await db.AssessmentScores.Where(s => s.GradeRecordId == record.Id).ToListAsync(ct);
            foreach (var (componentId, score) in proposed.Scores)
            {
                var component = components.FirstOrDefault(c => c.Id == componentId)
                                ?? throw new InvalidOperationException("An assessment in this request no longer exists.");
                if (score < 0 || score > component.MaxScore)
                    throw new InvalidOperationException($"{component.Name} is out of {MarkText(component.MaxScore)}.");
                var row = existing.FirstOrDefault(s => s.AssessmentComponentId == componentId);
                if (row == null) { row = new AssessmentScore(record.Id, componentId, score, reviewerId); db.AssessmentScores.Add(row); existing.Add(row); }
                else row.Change(score, reviewerId);
            }
            record.ApplySchoolCorrection(Math.Min(100m, existing.Sum(s => s.Score)), record.Descriptor);
        }
        if (proposed.Descriptor.HasValue) record.ApplySchoolCorrection(record.FinalScore, proposed.Descriptor);

        // An approved result follows the correction: the pupil's average and the class's ranks are worked out again.
        var semesterId = await db.CourseSections.Where(s => s.Id == record.CourseSectionId).Select(s => s.SemesterId).FirstAsync(ct);
        await db.SaveChangesAsync(ct);
        var termResult = await db.TermResults.FirstOrDefaultAsync(r => r.StudentId == record.StudentId && r.SemesterId == semesterId && r.ApprovedAtUtc != null, ct);
        if (termResult != null) await TermResultRules.RefreshApprovedAsync(db, termResult.ClassGroupId, semesterId, ct);
    }
}

// ---------- Handlers ----------

public class SchoolMarkHandlers :
    IRequestHandler<GetMarksheetQuery, MarksheetDto>,
    IRequestHandler<SetAssessmentsCommand, List<AssessmentComponentDto>>,
    IRequestHandler<SaveMarksCommand, int>,
    IRequestHandler<SubmitMarksCommand, int>,
    IRequestHandler<RequestMarkChangeCommand, Guid>
{
    private readonly ISMSDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly INotifier _notifier;

    public SchoolMarkHandlers(ISMSDbContext db, ICurrentUserService current, INotifier notifier)
    {
        _db = db;
        _current = current;
        _notifier = notifier;
    }

    private Guid Me => _current.UserId ?? throw new ForbiddenAccessException("Sign in first.");
    private bool IsSuperAdmin => _current.IsInRole(nameof(UserRoleType.SuperAdmin));

    private sealed record SectionInfo(CourseSection Section, string Code, string Title, string ClassName, string SemesterName, int? GradeOrder, Guid? HomeroomTeacherUserId);

    private async Task<SectionInfo> LoadAsync(Guid sectionId, CancellationToken ct)
    {
        var section = await _db.CourseSections.Include(s => s.Course).Include(s => s.Semester).FirstOrDefaultAsync(s => s.Id == sectionId, ct)
                      ?? throw new KeyNotFoundException("Subject class not found.");
        if (section.ClassGroupId == null) throw new InvalidOperationException("This course is not a subject class of a school class.");
        var cls = await _db.ClassGroups.AsNoTracking().Include(c => c.Grade).FirstAsync(c => c.Id == section.ClassGroupId, ct);
        return new SectionInfo(section, section.Course.Code, section.Course.Title, Classes.ClassRules.DisplayName(cls.Grade.Name, cls.Name),
            section.Semester.Name, cls.Grade.GradeOrder, cls.HomeroomTeacherUserId);
    }

    private bool CanEdit(SectionInfo info) => IsSuperAdmin || (_current.UserId.HasValue && info.Section.InstructorId == _current.UserId);

    private void EnsureCanEdit(SectionInfo info)
    {
        if (!CanEdit(info)) throw new ForbiddenAccessException("Only the subject's teacher can enter its marks.");
    }

    private void EnsureCanRead(SectionInfo info)
    {
        if (CanEdit(info) || SchoolResultAccess.IsLeaderOrOffice(_current) || (_current.UserId.HasValue && info.HomeroomTeacherUserId == _current.UserId)) return;
        throw new ForbiddenAccessException("You cannot see the marks of this subject class.");
    }

    public async Task<MarksheetDto> Handle(GetMarksheetQuery request, CancellationToken ct)
    {
        var info = await LoadAsync(request.SectionId, ct);
        EnsureCanRead(info);
        var section = info.Section;
        bool kindergarten = SchoolMarkRules.IsKindergarten(info.GradeOrder);

        await Grades.GradePosting.EnsureRecordsAsync(_db, section.Id, ct);
        var components = kindergarten ? new List<AssessmentComponent>() : await SchoolMarkRules.EnsureAssessmentsAsync(_db, section.CourseId, section.SemesterId, ct);
        var componentIds = components.Select(c => c.Id).ToList();

        var records = await SchoolMarkRules.ActiveRecords(_db, section.Id).AsNoTracking()
            .Select(g => new { g.Id, g.StudentId, g.Student.StudentIdNumber, g.Student.User.FirstName, g.Student.User.LastName, g.FinalScore, g.Descriptor, g.IsLocked })
            .ToListAsync(ct);
        var recordIds = records.Select(r => r.Id).ToList();
        var scores = await _db.AssessmentScores.AsNoTracking().Where(s => recordIds.Contains(s.GradeRecordId)).ToListAsync(ct);
        var pending = await _db.GradeChangeRequests.AsNoTracking()
            .Where(r => recordIds.Contains(r.GradeRecordId) && r.Status == ApprovalStatus.Pending).Select(r => r.GradeRecordId).ToListAsync(ct);
        bool anyScore = componentIds.Count > 0 && await _db.AssessmentScores.AnyAsync(s => componentIds.Contains(s.AssessmentComponentId), ct);

        var pupils = records.OrderBy(r => r.LastName).ThenBy(r => r.FirstName).Select(r =>
        {
            var mine = scores.Where(s => s.GradeRecordId == r.Id).ToDictionary(s => s.AssessmentComponentId, s => s.Score);
            bool complete = kindergarten ? r.Descriptor.HasValue : components.All(c => mine.ContainsKey(c.Id));
            return new MarksheetPupilDto(r.Id, r.StudentId, r.StudentIdNumber, $"{r.FirstName} {r.LastName}".Trim(), mine, r.FinalScore,
                r.Descriptor, complete, r.IsLocked, pending.Contains(r.Id));
        }).ToList();

        bool submitted = pupils.Count > 0 && pupils.All(p => p.IsLocked);
        bool canEdit = CanEdit(info);
        return new MarksheetDto(section.Id, info.Code, info.Title, info.ClassName, section.SemesterId, info.SemesterName, kindergarten,
            submitted, canEdit && !submitted, canEdit && !kindergarten && !anyScore,
            components.Select(c => new AssessmentComponentDto(c.Id, c.Name, c.MaxScore, c.SortOrder)).ToList(), pupils);
    }

    public async Task<List<AssessmentComponentDto>> Handle(SetAssessmentsCommand request, CancellationToken ct)
    {
        var info = await LoadAsync(request.SectionId, ct);
        EnsureCanEdit(info);
        if (SchoolMarkRules.IsKindergarten(info.GradeOrder))
            throw new InvalidOperationException("Kindergarten results are descriptions, not marks, so there are no assessments to set.");

        var section = info.Section;
        var old = await _db.AssessmentComponents.Where(c => c.CourseId == section.CourseId && c.SemesterId == section.SemesterId).ToListAsync(ct);
        var oldIds = old.Select(c => c.Id).ToList();
        if (oldIds.Count > 0 && await _db.AssessmentScores.AnyAsync(s => oldIds.Contains(s.AssessmentComponentId), ct))
            throw new InvalidOperationException($"Marks have already been entered for {info.Code} this semester, so its assessments can no longer change.");

        _db.AssessmentComponents.RemoveRange(old);
        await _db.SaveChangesAsync(ct); // the names are unique per subject and semester, so the old ones go first
        var created = request.Components.Select((c, i) => new AssessmentComponent(section.CourseId, section.SemesterId, c.Name, c.MaxScore, i)).ToList();
        _db.AssessmentComponents.AddRange(created);
        await _db.SaveChangesAsync(ct);
        return created.Select(c => new AssessmentComponentDto(c.Id, c.Name, c.MaxScore, c.SortOrder)).ToList();
    }

    public async Task<int> Handle(SaveMarksCommand request, CancellationToken ct)
    {
        var info = await LoadAsync(request.SectionId, ct);
        EnsureCanEdit(info);
        var section = info.Section;
        bool kindergarten = SchoolMarkRules.IsKindergarten(info.GradeOrder);
        if (kindergarten && request.Marks is { Count: > 0 }) throw new InvalidOperationException("Kindergarten results are descriptions, not marks.");
        if (!kindergarten && request.Descriptors is { Count: > 0 }) throw new InvalidOperationException("Descriptions are for kindergarten; enter marks for this subject.");

        var touched = (request.Marks ?? new()).Select(m => m.GradeRecordId).Concat((request.Descriptors ?? new()).Select(d => d.GradeRecordId)).Distinct().ToList();
        var records = await SchoolMarkRules.ActiveRecords(_db, section.Id).Where(g => touched.Contains(g.Id)).ToListAsync(ct);
        if (records.Count != touched.Count) throw new InvalidOperationException("Some of these pupils are not in this subject class.");
        var locked = records.FirstOrDefault(r => r.IsLocked);
        if (locked != null) throw new InvalidOperationException("Some of these marks have been submitted. Ask for a mark change instead.");

        int changed = 0;
        if (kindergarten)
        {
            foreach (var d in request.Descriptors!)
            {
                var record = records.First(r => r.Id == d.GradeRecordId);
                if (record.Descriptor == d.Descriptor) continue;
                record.SetDescriptor(d.Descriptor);
                changed++;
            }
        }
        else
        {
            var components = await _db.AssessmentComponents.Where(c => c.CourseId == section.CourseId && c.SemesterId == section.SemesterId).ToListAsync(ct);
            var existing = await _db.AssessmentScores.Where(s => touched.Contains(s.GradeRecordId)).ToListAsync(ct);
            foreach (var m in request.Marks!)
            {
                var component = components.FirstOrDefault(c => c.Id == m.ComponentId)
                                ?? throw new InvalidOperationException("That assessment does not belong to this subject.");
                var row = existing.FirstOrDefault(s => s.GradeRecordId == m.GradeRecordId && s.AssessmentComponentId == m.ComponentId);
                if (m.Score is null)
                {
                    if (row == null) continue;
                    _db.AssessmentScores.Remove(row);
                    existing.Remove(row);
                }
                else
                {
                    if (m.Score > component.MaxScore)
                        throw new InvalidOperationException($"{component.Name} is out of {SchoolMarkRules.MarkText(component.MaxScore)}; {SchoolMarkRules.MarkText(m.Score.Value)} is too high.");
                    if (row == null) { row = new AssessmentScore(m.GradeRecordId, m.ComponentId, m.Score.Value, Me); _db.AssessmentScores.Add(row); existing.Add(row); }
                    else if (row.Score == Math.Round(m.Score.Value, 2)) continue;
                    else row.Change(m.Score.Value, Me);
                }
                changed++;
            }
            foreach (var record in records)
                record.SetSchoolMark(Math.Min(100m, existing.Where(s => s.GradeRecordId == record.Id).Sum(s => s.Score)));
        }
        await _db.SaveChangesAsync(ct);
        return changed;
    }

    public async Task<int> Handle(SubmitMarksCommand request, CancellationToken ct)
    {
        var info = await LoadAsync(request.SectionId, ct);
        EnsureCanEdit(info);
        var sheet = await GetMarksheetAsync(request.SectionId, ct);
        var open = sheet.Pupils.Where(p => !p.IsLocked).ToList();
        if (open.Count == 0) throw new InvalidOperationException(sheet.Pupils.Count == 0 ? "There are no pupils in this subject class." : "These marks are already submitted.");
        var incomplete = open.Where(p => !p.IsComplete).Select(p => p.Name).ToList();
        if (incomplete.Count > 0)
            throw new InvalidOperationException($"Enter every {(sheet.IsKindergarten ? "description" : "mark")} first (enter 0 for a missed assessment). Missing: {string.Join(", ", incomplete.Take(10))}{(incomplete.Count > 10 ? "…" : "")}.");

        var ids = open.Select(p => p.GradeRecordId).ToList();
        var records = await _db.GradeRecords.Where(g => ids.Contains(g.Id)).ToListAsync(ct);
        foreach (var r in records) r.SubmitToRegistrar();
        if (info.HomeroomTeacherUserId.HasValue && info.HomeroomTeacherUserId != Me)
            _notifier.Notify(info.HomeroomTeacherUserId.Value, "Marks submitted", $"The {info.Title} marks for {info.ClassName} ({info.SemesterName}) have been submitted.");
        await _db.SaveChangesAsync(ct);
        return records.Count;
    }

    private Task<MarksheetDto> GetMarksheetAsync(Guid sectionId, CancellationToken ct) => Handle(new GetMarksheetQuery(sectionId), ct);

    public async Task<Guid> Handle(RequestMarkChangeCommand request, CancellationToken ct)
    {
        var record = await _db.GradeRecords.FirstOrDefaultAsync(g => g.Id == request.GradeRecordId, ct)
                     ?? throw new KeyNotFoundException("Mark not found.");
        var info = await LoadAsync(record.CourseSectionId, ct);
        if (!(_current.UserId.HasValue && info.Section.InstructorId == _current.UserId))
            throw new ForbiddenAccessException("Only the subject's teacher can ask for a mark change.");
        if (!record.IsLocked) throw new InvalidOperationException("These marks are not submitted yet, so you can still change them yourself.");
        if (await _db.GradeChangeRequests.AnyAsync(r => r.GradeRecordId == record.Id && r.Status == ApprovalStatus.Pending, ct))
            throw new InvalidOperationException("A change for this mark is already waiting for approval.");

        bool kindergarten = SchoolMarkRules.IsKindergarten(info.GradeOrder);
        string oldText, newText;
        decimal newTotal = record.FinalScore;
        SchoolMarkRules.ProposedMarks proposed;
        if (kindergarten)
        {
            if (request.Descriptor is null || request.Marks is { Count: > 0 }) throw new InvalidOperationException("Give the corrected description.");
            if (request.Descriptor == record.Descriptor) throw new InvalidOperationException("That is the description already given.");
            proposed = new(null, request.Descriptor);
            oldText = SchoolMarkRules.DescriptorText(record.Descriptor);
            newText = SchoolMarkRules.DescriptorText(request.Descriptor);
        }
        else
        {
            if (request.Marks is not { Count: > 0 } || request.Descriptor.HasValue) throw new InvalidOperationException("Give the corrected marks.");
            var components = await _db.AssessmentComponents.Where(c => c.CourseId == info.Section.CourseId && c.SemesterId == info.Section.SemesterId).ToListAsync(ct);
            var current = await _db.AssessmentScores.Where(s => s.GradeRecordId == record.Id).ToDictionaryAsync(s => s.AssessmentComponentId, s => s.Score, ct);
            var scores = new Dictionary<Guid, decimal>();
            foreach (var m in request.Marks)
            {
                var component = components.FirstOrDefault(c => c.Id == m.ComponentId)
                                ?? throw new InvalidOperationException("That assessment does not belong to this subject.");
                if (m.Score > component.MaxScore)
                    throw new InvalidOperationException($"{component.Name} is out of {SchoolMarkRules.MarkText(component.MaxScore)}.");
                scores[m.ComponentId] = Math.Round(m.Score, 2);
            }
            var after = new Dictionary<Guid, decimal>(current);
            foreach (var (k, v) in scores) after[k] = v;
            newTotal = Math.Min(100m, after.Values.Sum());
            if (scores.All(s => current.TryGetValue(s.Key, out var old) && old == s.Value)) throw new InvalidOperationException("These are the marks already given.");
            proposed = new(scores, null);
            oldText = SchoolMarkRules.MarkText(record.FinalScore);
            newText = SchoolMarkRules.MarkText(newTotal);
        }

        var change = GradeChangeRequest.ForSchoolMarks(record.Id, Me, record.FinalScore, newTotal, oldText, newText, request.Justification,
            JsonSerializer.Serialize(proposed));
        _db.GradeChangeRequests.Add(change);
        await _db.SaveChangesAsync(ct);
        return change.Id;
    }
}

public static class SchoolResultAccess
{
    /// <summary>School leaders and the registrar: they can read any class's marks and results.</summary>
    public static bool IsLeaderOrOffice(ICurrentUserService current) =>
        current.IsInRole(nameof(UserRoleType.Dean)) || current.IsInRole(nameof(UserRoleType.AcademicVP)) ||
        current.IsInRole(nameof(UserRoleType.DepartmentHead)) || current.IsInRole(nameof(UserRoleType.Registrar)) ||
        current.IsInRole(nameof(UserRoleType.SuperAdmin));

    /// <summary>The principal (the Dean role, shown as "Principal" in a school) approves results; SuperAdmin can too.</summary>
    public static bool IsPrincipal(ICurrentUserService current) =>
        current.IsInRole(nameof(UserRoleType.Dean)) || current.IsInRole(nameof(UserRoleType.SuperAdmin));
}
