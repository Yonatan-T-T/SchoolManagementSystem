using SMS.Application.Common.Institution;
using SMS.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Enums;
using SMS.Domain.Entities.Students;

namespace SMS.Application.Features.DegreeAudit;

public record RequiredCourseStatusDto(Guid CourseId, string Code, string Title, int Credits, string Status, string? Grade);

public record GraduationApplicationDto(
    Guid Id, Guid StudentId, string StudentIdNumber, string StudentName, string Status,
    string? StudentNote, string? DecisionNote, DateTime SubmittedAtUtc, DateTime? ReviewedAtUtc);

public record DegreeAuditDto(
    Guid StudentId, string StudentName, string ProgramCode, string ProgramName,
    int CreditsRequired, int CreditsEarned, int CreditsInProgress, int CreditsRemaining,
    decimal CumulativeGpa, decimal MinimumGpa,
    bool HasFinancialHold, bool HasAcademicHold, bool IsGraduated, DateOnly? GraduationDate,
    List<RequiredCourseStatusDto> RequiredCourses,
    List<string> Blockers,
    bool RequirementsComplete,   // every requirement is already met: the registrar may confer
    bool CanApply,               // requirements met or will be met by courses in progress
    GraduationApplicationDto? Application,
    int TransferCredits = 0);

public record ProgramRequirementsDto(Guid ProgramId, string Code, string Name, int TotalCreditsRequired, decimal MinimumGpa, List<Guid> RequiredCourseIds);

[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record GetDegreeAuditQuery(Guid StudentId) : IRequest<DegreeAuditDto>;
[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record ApplyForGraduationCommand(Guid StudentId, string? Note) : IRequest<Guid>;
[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record WithdrawGraduationApplicationCommand(Guid StudentId) : IRequest<Unit>;
[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record ListGraduationApplicationsQuery(string? Status, PageRequest? Page = null) : IRequest<Paged<GraduationApplicationDto>>;
[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record ReviewGraduationApplicationCommand(Guid ApplicationId, Guid ReviewerUserId, bool Approve, string? Note) : IRequest<Unit>;
[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record GetProgramRequirementsQuery(Guid ProgramId) : IRequest<ProgramRequirementsDto>;
[RequiresFeature(InstitutionFeature.DegreeAudit)]
public record SetProgramRequirementsCommand(Guid ProgramId, List<Guid> CourseIds) : IRequest<ProgramRequirementsDto>;

public class ApplyForGraduationValidator : AbstractValidator<ApplyForGraduationCommand>
{
    public ApplyForGraduationValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

public class ReviewGraduationValidator : AbstractValidator<ReviewGraduationApplicationCommand>
{
    public ReviewGraduationValidator()
    {
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve).WithMessage("Give a reason when rejecting an application.");
    }
}

public class DegreeAuditHandlers :
    IRequestHandler<GetDegreeAuditQuery, DegreeAuditDto>,
    IRequestHandler<ApplyForGraduationCommand, Guid>,
    IRequestHandler<WithdrawGraduationApplicationCommand, Unit>,
    IRequestHandler<ListGraduationApplicationsQuery, Paged<GraduationApplicationDto>>,
    IRequestHandler<ReviewGraduationApplicationCommand, Unit>,
    IRequestHandler<GetProgramRequirementsQuery, ProgramRequirementsDto>,
    IRequestHandler<SetProgramRequirementsCommand, ProgramRequirementsDto>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;

    public DegreeAuditHandlers(ISMSDbContext db, INotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    private static GraduationApplicationDto ToDto(GraduationApplication a, Student s) =>
        new(a.Id, a.StudentId, s.StudentIdNumber, $"{s.User.FirstName} {s.User.LastName}", a.Status.ToString(),
            a.StudentNote, a.DecisionNote, a.CreatedAtUtc, a.ReviewedAtUtc);

    // ---- Audit ----------------------------------------------------------------------------

    public async Task<DegreeAuditDto> Handle(GetDegreeAuditQuery request, CancellationToken ct)
    {
        var student = await _db.Students.AsNoTracking().Include(s => s.User).Include(s => s.Program)
                          .FirstOrDefaultAsync(s => s.Id == request.StudentId, ct)
                      ?? throw new KeyNotFoundException("Student not found.");

        var enrollments = await _db.Enrollments.AsNoTracking()
            .Include(e => e.CourseSection).ThenInclude(cs => cs.Course)
            .Include(e => e.GradeRecord)
            .Where(e => e.StudentId == student.Id)
            .ToListAsync(ct);

        // Best approved passing result per course (a retake replaces a weaker earlier attempt).
        var passed = enrollments
            .Where(e => e.GradeRecord != null && e.GradeRecord.ApprovedByRegistrarAtUtc != null && e.GradeRecord.GradePoints > 0m)
            .GroupBy(e => e.CourseSection.CourseId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.GradeRecord!.GradePoints).First());

        // Approved transfer credit satisfies a mapped course (grade shown as "TR") and adds credits; it never touches GPA.
        var transfers = await _db.TransferCredits.AsNoTracking()
            .Where(t => t.StudentId == student.Id && t.Status == SMS.Domain.Entities.Students.TransferCreditStatus.Approved).ToListAsync(ct);
        var transferredCourseIds = transfers.Where(t => t.MappedCourseId != null).Select(t => t.MappedCourseId!.Value).ToHashSet();

        var inProgress = enrollments
            .Where(e => e.Status == EnrollmentStatus.Enrolled && !passed.ContainsKey(e.CourseSection.CourseId) && !transferredCourseIds.Contains(e.CourseSection.CourseId))
            .GroupBy(e => e.CourseSection.CourseId)
            .ToDictionary(g => g.Key, g => g.First());

        var requiredIds = await _db.ProgramRequiredCourses.AsNoTracking()
            .Where(r => r.ProgramId == student.ProgramId).Select(r => r.CourseId).ToListAsync(ct);
        var requiredCourses = await _db.Courses.AsNoTracking().Where(c => requiredIds.Contains(c.Id)).OrderBy(c => c.Code).ToListAsync(ct);

        var required = requiredCourses.Select(c =>
            passed.TryGetValue(c.Id, out var p)
                ? new RequiredCourseStatusDto(c.Id, c.Code, c.Title, c.Credits, "Satisfied", p.GradeRecord!.FinalLetterGrade)
                : transferredCourseIds.Contains(c.Id)
                    ? new RequiredCourseStatusDto(c.Id, c.Code, c.Title, c.Credits, "Satisfied", "TR")
                : inProgress.ContainsKey(c.Id)
                    ? new RequiredCourseStatusDto(c.Id, c.Code, c.Title, c.Credits, "InProgress", null)
                    : new RequiredCourseStatusDto(c.Id, c.Code, c.Title, c.Credits, "Missing", null)).ToList();

        int transferCredits = transfers.Where(t => t.MappedCourseId == null || !passed.ContainsKey(t.MappedCourseId.Value)).Sum(t => t.CreditsAwarded);
        int earned = passed.Values.Sum(e => e.CourseSection.Course.Credits) + transferCredits;
        int inProgressCredits = inProgress.Values.Sum(e => e.CourseSection.Course.Credits);
        int requiredCredits = student.Program.TotalCreditsRequired;
        decimal minGpa = student.Program.MinimumGraduationGpa;

        var blockers = new List<string>();      // things that stop conferral today
        var unfixable = new List<string>();     // things in-progress work cannot fix
        foreach (var r in required.Where(r => r.Status == "Missing")) { blockers.Add($"Required course {r.Code} has not been taken."); unfixable.Add(r.Code); }
        foreach (var r in required.Where(r => r.Status == "InProgress")) blockers.Add($"Required course {r.Code} is still in progress.");
        if (earned < requiredCredits)
            blockers.Add($"{requiredCredits - earned} more credit(s) needed ({earned}/{requiredCredits}).");
        if (earned + inProgressCredits < requiredCredits) unfixable.Add("credits");
        if (student.CumulativeGpa < minGpa) { blockers.Add($"Cumulative GPA {student.CumulativeGpa:0.00} is below the required {minGpa:0.00}."); unfixable.Add("gpa"); }
        if (student.HasActiveFinancialHold) blockers.Add("An active financial hold must be cleared.");
        if (student.HasActiveAcademicHold) blockers.Add("An active academic hold must be cleared.");
        if (student.AcademicStanding is AcademicStanding.Suspended or AcademicStanding.Dismissed)
            blockers.Add($"Academic standing is {student.AcademicStanding}.");

        bool complete = blockers.Count == 0;
        bool graduated = student.IsGraduated;
        // Applying is allowed while only in-progress work (not missing courses/GPA) stands in the way.
        bool canApply = !graduated && unfixable.Count == 0
                        && !student.HasActiveFinancialHold && !student.HasActiveAcademicHold
                        && student.AcademicStanding is not (AcademicStanding.Suspended or AcademicStanding.Dismissed);

        var app = await _db.GraduationApplications.AsNoTracking()
            .Where(a => a.StudentId == student.Id).OrderByDescending(a => a.CreatedAtUtc).FirstOrDefaultAsync(ct);

        return new DegreeAuditDto(
            student.Id, $"{student.User.FirstName} {student.User.LastName}", student.Program.Code, student.Program.Name,
            requiredCredits, earned, inProgressCredits, Math.Max(0, requiredCredits - earned),
            student.CumulativeGpa, minGpa, student.HasActiveFinancialHold, student.HasActiveAcademicHold,
            graduated, student.GraduationDate, required, graduated ? new List<string>() : blockers,
            !graduated && complete, canApply, app == null ? null : ToDto(app, student), transferCredits);
    }

    // ---- Student applies / withdraws ------------------------------------------------------

    public async Task<Guid> Handle(ApplyForGraduationCommand request, CancellationToken ct)
    {
        var audit = await Handle(new GetDegreeAuditQuery(request.StudentId), ct);
        if (audit.IsGraduated) throw new InvalidOperationException("This student has already graduated.");
        if (!audit.CanApply)
            throw new InvalidOperationException("You cannot apply yet: " + string.Join(" ", audit.Blockers));
        if (audit.Application?.Status == nameof(GraduationApplicationStatus.Pending))
            throw new InvalidOperationException("A graduation application is already pending.");

        var app = new GraduationApplication(request.StudentId, request.Note);
        _db.GraduationApplications.Add(app);
        await _db.SaveChangesAsync(ct);
        return app.Id;
    }

    public async Task<Unit> Handle(WithdrawGraduationApplicationCommand request, CancellationToken ct)
    {
        var app = await _db.GraduationApplications
                      .Where(a => a.StudentId == request.StudentId && a.Status == GraduationApplicationStatus.Pending)
                      .FirstOrDefaultAsync(ct)
                  ?? throw new KeyNotFoundException("No pending graduation application.");
        app.Withdraw();
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    // ---- Registrar ------------------------------------------------------------------------

    public async Task<Paged<GraduationApplicationDto>> Handle(ListGraduationApplicationsQuery request, CancellationToken ct)
    {
        var q = _db.GraduationApplications.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<GraduationApplicationStatus>(request.Status, true, out var st))
            q = q.Where(a => a.Status == st);
        var paged = await q.OrderByDescending(a => a.CreatedAtUtc).ThenBy(a => a.Id).ToPagedAsync(request.Page, ct);
        var apps = paged.Items;
        var ids = apps.Select(a => a.StudentId).Distinct().ToList();
        var students = await _db.Students.AsNoTracking().Include(s => s.User).Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        return new Paged<GraduationApplicationDto>(apps.Select(a => ToDto(a, students[a.StudentId])).ToList(), paged.Total);
    }

    public async Task<Unit> Handle(ReviewGraduationApplicationCommand request, CancellationToken ct)
    {
        var app = await _db.GraduationApplications.FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct)
                  ?? throw new KeyNotFoundException("Application not found.");
        if (app.Status != GraduationApplicationStatus.Pending)
            throw new InvalidOperationException($"Application is already {app.Status}.");

        var student = await _db.Students.FirstAsync(s => s.Id == app.StudentId, ct);

        if (request.Approve)
        {
            var audit = await Handle(new GetDegreeAuditQuery(app.StudentId), ct);
            if (!audit.RequirementsComplete)
                throw new InvalidOperationException("Degree requirements are not complete: " + string.Join(" ", audit.Blockers));
            app.Decide(GraduationApplicationStatus.Conferred, request.ReviewerUserId, request.Note);
            student.Graduate(DateOnly.FromDateTime(DateTime.UtcNow));
            _notifier.Notify(student.UserId, "Degree conferred", $"Congratulations! Your {audit.ProgramName} degree has been conferred.");
        }
        else
        {
            app.Decide(GraduationApplicationStatus.Rejected, request.ReviewerUserId, request.Note);
            _notifier.Notify(student.UserId, "Graduation application declined", request.Note ?? "Your graduation application was declined.");
        }

        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    // ---- Program requirements -------------------------------------------------------------

    public async Task<ProgramRequirementsDto> Handle(GetProgramRequirementsQuery request, CancellationToken ct)
    {
        var p = await _db.Programs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.ProgramId, ct)
                ?? throw new KeyNotFoundException("Program not found.");
        var ids = await _db.ProgramRequiredCourses.AsNoTracking().Where(r => r.ProgramId == p.Id).Select(r => r.CourseId).ToListAsync(ct);
        return new ProgramRequirementsDto(p.Id, p.Code, p.Name, p.TotalCreditsRequired, p.MinimumGraduationGpa, ids);
    }

    public async Task<ProgramRequirementsDto> Handle(SetProgramRequirementsCommand request, CancellationToken ct)
    {
        var p = await _db.Programs.FirstOrDefaultAsync(x => x.Id == request.ProgramId, ct)
                ?? throw new KeyNotFoundException("Program not found.");
        var wanted = request.CourseIds.Distinct().ToList();
        var found = await _db.Courses.Where(c => wanted.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
        if (found.Count != wanted.Count) throw new KeyNotFoundException("One or more courses do not exist.");

        var existing = await _db.ProgramRequiredCourses.Where(r => r.ProgramId == p.Id).ToListAsync(ct);
        _db.ProgramRequiredCourses.RemoveRange(existing.Where(r => !wanted.Contains(r.CourseId)));
        foreach (var id in wanted.Where(id => existing.All(r => r.CourseId != id)))
            _db.ProgramRequiredCourses.Add(new ProgramRequiredCourse(p.Id, id));
        await _db.SaveChangesAsync(ct);
        return new ProgramRequirementsDto(p.Id, p.Code, p.Name, p.TotalCreditsRequired, p.MinimumGraduationGpa, wanted);
    }
}
