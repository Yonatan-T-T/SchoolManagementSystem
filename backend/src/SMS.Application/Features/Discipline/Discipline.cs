using SMS.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Students;

namespace SMS.Application.Features.Discipline;

/// <summary>What staff see. Includes who reported it.</summary>
public record IncidentDto(
    Guid Id, Guid StudentId, string StudentName, string StudentIdNumber, string ReportedByName, DateOnly OccurredOn, string Category,
    string Description, string Status, string? StudentStatement, string Sanction, string? DecisionNotes, DateOnly? SanctionStart, DateOnly? SanctionEnd,
    string? DecidedByName, DateTime? DecidedAtUtc, string? AppealGrounds, DateTime? AppealedAtUtc, string? AppealNotes, bool? AppealUpheld, DateTime CreatedAtUtc);

/// <summary>What the student sees: the allegation and the outcome, not who reported it.</summary>
public record MyIncidentDto(
    Guid Id, DateOnly OccurredOn, string Category, string Description, string Status, string? StudentStatement, string Sanction, string? DecisionNotes,
    DateOnly? SanctionStart, DateOnly? SanctionEnd, DateTime? DecidedAtUtc, bool CanRespond, bool CanAppeal, DateTime? AppealDeadlineUtc,
    string? AppealGrounds, string? AppealNotes, bool? AppealUpheld);

public record DisciplineStudentDto(Guid StudentId, string Name, string StudentIdNumber);

public record ListIncidentsQuery(Guid ActorUserId, bool Board, IncidentStatus? Status, PageRequest? Page = null) : IRequest<Paged<IncidentDto>>;
public record SearchDisciplineStudentsQuery(string Search) : IRequest<List<DisciplineStudentDto>>;
public record ReportIncidentCommand(Guid ActorUserId, Guid StudentId, DateOnly OccurredOn, IncidentCategory Category, string Description) : IRequest<Guid>;
/// <summary>Sanction.None with Dismiss = true closes the case without finding.</summary>
public record DecideIncidentCommand(Guid ActorUserId, Guid IncidentId, bool Dismiss, Sanction Sanction, string? Notes, DateOnly? Start, DateOnly? End) : IRequest<Unit>;
public record DecideAppealCommand(Guid ActorUserId, Guid IncidentId, bool Uphold, string? Notes) : IRequest<Unit>;
public record ListMyIncidentsQuery(Guid StudentId) : IRequest<List<MyIncidentDto>>;
public record AddStatementCommand(Guid StudentId, Guid IncidentId, string Text) : IRequest<Unit>;
public record AppealIncidentCommand(Guid StudentId, Guid IncidentId, string Grounds) : IRequest<Unit>;

public class ReportIncidentValidator : AbstractValidator<ReportIncidentCommand>
{
    public ReportIncidentValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.OccurredOn).Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow)).WithMessage("The incident date cannot be in the future.");
    }
}

public class DecideIncidentValidator : AbstractValidator<DecideIncidentCommand>
{
    public DecideIncidentValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Notes).NotEmpty().When(x => !x.Dismiss && x.Sanction != Sanction.None).WithMessage("Explain the reason for the sanction.");
        RuleFor(x => x.Sanction).IsInEnum();
    }
}

public class AddStatementValidator : AbstractValidator<AddStatementCommand>
{
    public AddStatementValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
}

public class AppealValidator : AbstractValidator<AppealIncidentCommand>
{
    public AppealValidator() => RuleFor(x => x.Grounds).NotEmpty().MinimumLength(10).MaximumLength(2000);
}

public static class DisciplineRules
{
    /// <summary>The case, if any, that currently stops this student registering.</summary>
    public static async Task<DisciplinaryIncident?> RegistrationBlockAsync(ISMSDbContext db, Guid studentId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cases = await db.DisciplinaryIncidents.AsNoTracking()
            .Where(i => i.StudentId == studentId && (i.Status == IncidentStatus.Decided || i.Status == IncidentStatus.Appealed) && (i.Sanction == Sanction.Suspension || i.Sanction == Sanction.Expulsion))
            .ToListAsync(ct);
        return cases.FirstOrDefault(c => c.BlocksRegistration(today));
    }
}

public class DisciplineHandlers :
    IRequestHandler<ListIncidentsQuery, Paged<IncidentDto>>,
    IRequestHandler<SearchDisciplineStudentsQuery, List<DisciplineStudentDto>>,
    IRequestHandler<ReportIncidentCommand, Guid>,
    IRequestHandler<DecideIncidentCommand, Unit>,
    IRequestHandler<DecideAppealCommand, Unit>,
    IRequestHandler<ListMyIncidentsQuery, List<MyIncidentDto>>,
    IRequestHandler<AddStatementCommand, Unit>,
    IRequestHandler<AppealIncidentCommand, Unit>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;
    public DisciplineHandlers(ISMSDbContext db, INotifier notifier) { _db = db; _notifier = notifier; }

    public async Task<Paged<IncidentDto>> Handle(ListIncidentsQuery r, CancellationToken ct)
    {
        var q = _db.DisciplinaryIncidents.AsNoTracking().AsQueryable();
        if (!r.Board) q = q.Where(i => i.ReportedByUserId == r.ActorUserId);
        if (r.Status != null) q = q.Where(i => i.Status == r.Status);
        var paged = await q.OrderByDescending(i => i.CreatedAtUtc).ThenBy(i => i.Id).Select(i => new
        {
            i, StudentName = i.Student.User.FirstName + " " + i.Student.User.LastName, i.Student.StudentIdNumber,
        }).ToPagedAsync(r.Page, ct);
        var rows = paged.Items;

        var userIds = rows.SelectMany(x => new[] { x.i.ReportedByUserId, x.i.DecidedByUserId ?? Guid.Empty }).Where(g => g != Guid.Empty).Distinct().ToList();
        var names = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, ct);
        string Name(Guid? id) => id != null && names.TryGetValue(id.Value, out var n) ? n : "—";

        var dtos = rows.Select(x => new IncidentDto(x.i.Id, x.i.StudentId, x.StudentName, x.StudentIdNumber, Name(x.i.ReportedByUserId), x.i.OccurredOn,
            x.i.Category.ToString(), x.i.Description, x.i.Status.ToString(), x.i.StudentStatement, x.i.Sanction.ToString(), x.i.DecisionNotes,
            x.i.SanctionStart, x.i.SanctionEnd, x.i.DecidedByUserId == null ? null : Name(x.i.DecidedByUserId), x.i.DecidedAtUtc,
            x.i.AppealGrounds, x.i.AppealedAtUtc, x.i.AppealNotes, x.i.AppealUpheldSanction, x.i.CreatedAtUtc)).ToList();
        return new Paged<IncidentDto>(dtos, paged.Total);
    }

    public async Task<List<DisciplineStudentDto>> Handle(SearchDisciplineStudentsQuery r, CancellationToken ct)
    {
        var term = (r.Search?.Trim() ?? "").ToLower();
        if (term.Length < 2) return new();
        return await _db.Students.AsNoTracking()
            .Where(s => s.StudentIdNumber.ToLower().Contains(term) || s.User.FirstName.ToLower().Contains(term) || s.User.LastName.ToLower().Contains(term))
            .OrderBy(s => s.User.LastName).Take(10)
            .Select(s => new DisciplineStudentDto(s.Id, s.User.FirstName + " " + s.User.LastName, s.StudentIdNumber)).ToListAsync(ct);
    }

    public async Task<Guid> Handle(ReportIncidentCommand r, CancellationToken ct)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == r.StudentId, ct) ?? throw new KeyNotFoundException("Student not found.");
        if (student.UserId == r.ActorUserId) throw new ForbiddenAccessException("You cannot file a report about yourself.");
        var incident = new DisciplinaryIncident(student.Id, r.ActorUserId, r.OccurredOn, r.Category, r.Description);
        _db.DisciplinaryIncidents.Add(incident);
        _notifier.Notify(student.UserId, "A conduct report was filed", "A report about you has been filed. Open Discipline in the portal to read it and add your response before the board decides.");
        await _db.SaveChangesAsync(ct);
        return incident.Id;
    }

    public async Task<Unit> Handle(DecideIncidentCommand r, CancellationToken ct)
    {
        var i = await _db.DisciplinaryIncidents.Include(x => x.Student).FirstOrDefaultAsync(x => x.Id == r.IncidentId, ct) ?? throw new KeyNotFoundException("Case not found.");
        if (i.ReportedByUserId == r.ActorUserId) throw new ForbiddenAccessException("The person who reported a case cannot decide it.");
        if (r.Dismiss) i.Dismiss(r.ActorUserId, r.Notes);
        else i.Decide(r.ActorUserId, r.Sanction, r.Notes, r.Start, r.End);

        var outcome = r.Dismiss ? "The case was dismissed." : r.Sanction == Sanction.None ? "The case is closed without a sanction." : $"Decision: {r.Sanction}.";
        _notifier.Notify(i.Student.UserId, "Decision on your conduct case", outcome + (!r.Dismiss && r.Sanction != Sanction.None ? " You may appeal within 14 days." : ""));
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<Unit> Handle(DecideAppealCommand r, CancellationToken ct)
    {
        var i = await _db.DisciplinaryIncidents.Include(x => x.Student).FirstOrDefaultAsync(x => x.Id == r.IncidentId, ct) ?? throw new KeyNotFoundException("Case not found.");
        if (i.ReportedByUserId == r.ActorUserId) throw new ForbiddenAccessException("The person who reported a case cannot decide its appeal.");
        i.DecideAppeal(r.ActorUserId, r.Uphold, r.Notes);
        _notifier.Notify(i.Student.UserId, "Decision on your appeal", r.Uphold ? "Your appeal was not upheld. The sanction stands." : "Your appeal succeeded. The sanction has been withdrawn.");
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<List<MyIncidentDto>> Handle(ListMyIncidentsQuery r, CancellationToken ct)
    {
        var rows = await _db.DisciplinaryIncidents.AsNoTracking().Where(i => i.StudentId == r.StudentId).OrderByDescending(i => i.CreatedAtUtc).ToListAsync(ct);
        var now = DateTime.UtcNow;
        return rows.Select(i => new MyIncidentDto(i.Id, i.OccurredOn, i.Category.ToString(), i.Description, i.Status.ToString(), i.StudentStatement, i.Sanction.ToString(),
            i.DecisionNotes, i.SanctionStart, i.SanctionEnd, i.DecidedAtUtc, i.Status == IncidentStatus.Reported, i.CanAppeal(now),
            i.CanAppeal(now) ? i.DecidedAtUtc + DisciplinaryIncident.AppealWindow : null, i.AppealGrounds, i.AppealNotes, i.AppealUpheldSanction)).ToList();
    }

    private async Task<DisciplinaryIncident> Own(Guid studentId, Guid incidentId, CancellationToken ct) =>
        await _db.DisciplinaryIncidents.FirstOrDefaultAsync(i => i.Id == incidentId && i.StudentId == studentId, ct) ?? throw new KeyNotFoundException("Case not found.");

    public async Task<Unit> Handle(AddStatementCommand r, CancellationToken ct)
    {
        (await Own(r.StudentId, r.IncidentId, ct)).AddStatement(r.Text);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<Unit> Handle(AppealIncidentCommand r, CancellationToken ct)
    {
        (await Own(r.StudentId, r.IncidentId, ct)).Appeal(r.Grounds, DateTime.UtcNow);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
