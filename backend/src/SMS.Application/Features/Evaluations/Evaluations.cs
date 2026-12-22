using SMS.Application.Common.Institution;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Evaluations;

public record PendingEvaluationDto(Guid EnrollmentId, Guid CourseSectionId, string CourseCode, string CourseTitle, string SectionNumber,
    string InstructorName, string SemesterName, bool Submitted, bool WindowOpen, DateOnly OpensOn, DateOnly ClosesOn);

public record SectionEvaluationSummaryDto(
    Guid CourseSectionId, string CourseCode, string CourseTitle, string SectionNumber, string InstructorName, string SemesterName,
    int Responses, int Enrolled, bool Visible,
    double? Clarity, double? Organization, double? FairAssessment, double? Support, double? Overall, List<string> Comments);

[RequiresFeature(InstitutionFeature.CourseEvaluations)]
public record GetPendingEvaluationsQuery(Guid StudentId) : IRequest<List<PendingEvaluationDto>>;
[RequiresFeature(InstitutionFeature.CourseEvaluations)]
public record SubmitEvaluationCommand(Guid StudentId, Guid EnrollmentId, int Clarity, int Organization, int FairAssessment,
    int Support, int Overall, string? Comment) : IRequest<Unit>;
[RequiresFeature(InstitutionFeature.CourseEvaluations)]
public record GetInstructorEvaluationsQuery(Guid InstructorUserId) : IRequest<List<SectionEvaluationSummaryDto>>;
[RequiresFeature(InstitutionFeature.CourseEvaluations)]
public record GetEvaluationSummaryQuery(Guid? SemesterId) : IRequest<List<SectionEvaluationSummaryDto>>;

public static class EvaluationRules
{
    /// <summary>Results are withheld below this many responses so no single student can be identified.</summary>
    public const int MinimumResponses = 5;
    public const int OpensDaysBeforeEnd = 14;
    public const int ClosesDaysAfterEnd = 30;

    public static (DateOnly Opens, DateOnly Closes) Window(Semester s) =>
        (s.EndDate.AddDays(-OpensDaysBeforeEnd), s.EndDate.AddDays(ClosesDaysAfterEnd));
}

public class SubmitEvaluationValidator : AbstractValidator<SubmitEvaluationCommand>
{
    public SubmitEvaluationValidator()
    {
        foreach (var rule in new[] { RuleFor(x => x.Clarity), RuleFor(x => x.Organization), RuleFor(x => x.FairAssessment), RuleFor(x => x.Support), RuleFor(x => x.Overall) })
            rule.InclusiveBetween(1, 5).WithMessage("Ratings must be between 1 and 5.");
        RuleFor(x => x.Comment).MaximumLength(2000);
    }
}

public class EvaluationHandlers :
    IRequestHandler<GetPendingEvaluationsQuery, List<PendingEvaluationDto>>,
    IRequestHandler<SubmitEvaluationCommand, Unit>,
    IRequestHandler<GetInstructorEvaluationsQuery, List<SectionEvaluationSummaryDto>>,
    IRequestHandler<GetEvaluationSummaryQuery, List<SectionEvaluationSummaryDto>>
{
    private static readonly EnrollmentStatus[] Evaluable = [EnrollmentStatus.Enrolled, EnrollmentStatus.Completed];
    private readonly ISMSDbContext _db;

    public EvaluationHandlers(ISMSDbContext db) => _db = db;

    public async Task<List<PendingEvaluationDto>> Handle(GetPendingEvaluationsQuery r, CancellationToken ct)
    {
        var enrollments = await _db.Enrollments.AsNoTracking()
            .Include(e => e.CourseSection).ThenInclude(s => s.Course)
            .Include(e => e.CourseSection).ThenInclude(s => s.Semester)
            .Include(e => e.CourseSection).ThenInclude(s => s.Instructor)
            .Where(e => e.StudentId == r.StudentId && Evaluable.Contains(e.Status))
            .ToListAsync(ct);
        var ids = enrollments.Select(e => e.Id).ToList();
        var done = (await _db.EvaluationSubmissions.AsNoTracking().Where(s => ids.Contains(s.EnrollmentId)).Select(s => s.EnrollmentId).ToListAsync(ct)).ToHashSet();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return enrollments.Select(e =>
        {
            var (opens, closes) = EvaluationRules.Window(e.CourseSection.Semester);
            return new PendingEvaluationDto(e.Id, e.CourseSectionId, e.CourseSection.Course.Code, e.CourseSection.Course.Title,
                e.CourseSection.SectionNumber, e.CourseSection.Instructor?.FullName ?? "TBA", e.CourseSection.Semester.Name,
                done.Contains(e.Id), today >= opens && today <= closes, opens, closes);
        }).OrderByDescending(p => p.OpensOn).ToList();
    }

    public async Task<Unit> Handle(SubmitEvaluationCommand r, CancellationToken ct)
    {
        var e = await _db.Enrollments.Include(x => x.CourseSection).ThenInclude(s => s.Semester)
                    .FirstOrDefaultAsync(x => x.Id == r.EnrollmentId && x.StudentId == r.StudentId, ct)
                ?? throw new KeyNotFoundException("Enrollment not found.");
        if (!Evaluable.Contains(e.Status))
            throw new InvalidOperationException("Only courses you completed or are enrolled in can be evaluated.");

        var (opens, closes) = EvaluationRules.Window(e.CourseSection.Semester);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (today < opens || today > closes)
            throw new InvalidOperationException($"Evaluations for this course are open from {opens:yyyy-MM-dd} to {closes:yyyy-MM-dd}.");
        if (await _db.EvaluationSubmissions.AnyAsync(s => s.EnrollmentId == e.Id, ct))
            throw new InvalidOperationException("You have already evaluated this course.");

        _db.EvaluationSubmissions.Add(new EvaluationSubmission(e.Id));
        _db.CourseEvaluations.Add(new CourseEvaluation(e.CourseSectionId, e.CourseSection.InstructorId,
            r.Clarity, r.Organization, r.FairAssessment, r.Support, r.Overall, r.Comment));
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    private async Task<List<SectionEvaluationSummaryDto>> Summarise(IQueryable<CourseSection> sections, CancellationToken ct)
    {
        var list = await sections.AsNoTracking().Include(s => s.Course).Include(s => s.Semester).Include(s => s.Instructor).ToListAsync(ct);
        var ids = list.Select(s => s.Id).ToList();
        var evals = await _db.CourseEvaluations.AsNoTracking().Where(x => ids.Contains(x.CourseSectionId)).ToListAsync(ct);

        return list.Select(s =>
        {
            var mine = evals.Where(x => x.CourseSectionId == s.Id).ToList();
            bool visible = mine.Count >= EvaluationRules.MinimumResponses;
            double? Avg(Func<CourseEvaluation, int> f) => visible ? Math.Round(mine.Average(f), 2) : null;
            return new SectionEvaluationSummaryDto(s.Id, s.Course.Code, s.Course.Title, s.SectionNumber, s.Instructor?.FullName ?? "TBA",
                s.Semester.Name, mine.Count, s.CurrentEnrollment, visible,
                Avg(x => x.Clarity), Avg(x => x.Organization), Avg(x => x.FairAssessment), Avg(x => x.Support), Avg(x => x.Overall),
                visible ? mine.Where(x => x.Comment != null).OrderBy(x => x.Id).Select(x => x.Comment!).ToList() : new List<string>());
        }).OrderBy(x => x.SemesterName).ThenBy(x => x.CourseCode).ToList();
    }

    public Task<List<SectionEvaluationSummaryDto>> Handle(GetInstructorEvaluationsQuery r, CancellationToken ct) =>
        Summarise(_db.CourseSections.Where(s => s.InstructorId == r.InstructorUserId), ct);

    public Task<List<SectionEvaluationSummaryDto>> Handle(GetEvaluationSummaryQuery r, CancellationToken ct) =>
        Summarise(_db.CourseSections.Where(s => r.SemesterId == null || s.SemesterId == r.SemesterId), ct);
}
