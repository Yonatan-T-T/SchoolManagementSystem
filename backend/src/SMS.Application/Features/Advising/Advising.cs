using SMS.Application.Common.Institution;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.DegreeAudit;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Students;

namespace SMS.Application.Features.Advising;

public record AdviseeDto(
    Guid StudentId, string StudentIdNumber, string FullName, string Email, string ProgramCode,
    decimal CumulativeGpa, int CreditsEarned, string Standing, bool HasHold);
public record AdvisingNoteDto(Guid Id, string Text, bool VisibleToStudent, string AuthorName, DateTime CreatedAtUtc);
public record AdviseeDetailDto(AdviseeDto Advisee, DegreeAuditDto Audit, List<AdvisingNoteDto> Notes);
public record AdvisorInfoDto(Guid UserId, string FullName, string Email, string Title, string OfficeLocation);
public record StudentAdvisingDto(AdvisorInfoDto? Advisor, List<AdvisingNoteDto> Notes);
public record AdvisorLookupDto(Guid UserId, string FullName, string Department, int AdviseeCount);

[RequiresFeature(InstitutionFeature.Advising)]
public record AssignAdvisorCommand(Guid StudentId, Guid? AdvisorUserId) : IRequest<Unit>;
/// <summary>Assigns every student of a program who has no advisor yet. Returns how many were assigned.</summary>
[RequiresFeature(InstitutionFeature.Advising)]
public record AssignAdvisorToProgramCommand(Guid ProgramId, Guid AdvisorUserId) : IRequest<int>;
[RequiresFeature(InstitutionFeature.Advising)]
public record GetAdviseesQuery(Guid AdvisorUserId) : IRequest<List<AdviseeDto>>;
[RequiresFeature(InstitutionFeature.Advising)]
public record GetAdviseeDetailQuery(Guid AdvisorUserId, Guid StudentId) : IRequest<AdviseeDetailDto>;
[RequiresFeature(InstitutionFeature.Advising)]
public record AddAdvisingNoteCommand(Guid AdvisorUserId, Guid StudentId, string Text, bool VisibleToStudent) : IRequest<Guid>;
[RequiresFeature(InstitutionFeature.Advising)]
public record GetStudentAdvisingQuery(Guid StudentId) : IRequest<StudentAdvisingDto>;
[RequiresFeature(InstitutionFeature.Advising)]
public record ListAdvisorsQuery : IRequest<List<AdvisorLookupDto>>;

public class AddAdvisingNoteValidator : AbstractValidator<AddAdvisingNoteCommand>
{
    public AddAdvisingNoteValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
}

public class AdvisingHandlers :
    IRequestHandler<AssignAdvisorCommand, Unit>,
    IRequestHandler<AssignAdvisorToProgramCommand, int>,
    IRequestHandler<GetAdviseesQuery, List<AdviseeDto>>,
    IRequestHandler<GetAdviseeDetailQuery, AdviseeDetailDto>,
    IRequestHandler<AddAdvisingNoteCommand, Guid>,
    IRequestHandler<GetStudentAdvisingQuery, StudentAdvisingDto>,
    IRequestHandler<ListAdvisorsQuery, List<AdvisorLookupDto>>
{
    private readonly ISMSDbContext _db;
    private readonly IMediator _mediator;
    private readonly INotifier _notifier;

    public AdvisingHandlers(ISMSDbContext db, IMediator mediator, INotifier notifier)
    {
        _db = db;
        _mediator = mediator;
        _notifier = notifier;
    }

    private async Task EnsureAdvisor(Guid userId, CancellationToken ct)
    {
        if (!await _db.FacultyProfiles.AnyAsync(f => f.UserId == userId, ct))
            throw new InvalidOperationException("Only faculty members can be assigned as advisors.");
    }

    private static AdviseeDto ToDto(Student s) =>
        new(s.Id, s.StudentIdNumber, s.User.FullName, s.User.Email ?? "", s.Program.Code, s.CumulativeGpa, s.TotalCreditsEarned,
            s.AcademicStanding.ToString(), s.HasActiveFinancialHold || s.HasActiveAcademicHold);

    public async Task<Unit> Handle(AssignAdvisorCommand r, CancellationToken ct)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == r.StudentId, ct)
                      ?? throw new KeyNotFoundException("Student not found.");
        if (r.AdvisorUserId.HasValue) await EnsureAdvisor(r.AdvisorUserId.Value, ct);
        student.SetAdvisor(r.AdvisorUserId);
        if (r.AdvisorUserId.HasValue)
        {
            _notifier.Notify(student.UserId, "Advisor assigned", "You have a new academic advisor. See the Advising tab for details.");
            _notifier.Notify(r.AdvisorUserId.Value, "New advisee", $"A student was added to your advisee list.");
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<int> Handle(AssignAdvisorToProgramCommand r, CancellationToken ct)
    {
        await EnsureAdvisor(r.AdvisorUserId, ct);
        var students = await _db.Students.Where(s => s.ProgramId == r.ProgramId && s.AdvisorUserId == null).ToListAsync(ct);
        foreach (var s in students)
        {
            s.SetAdvisor(r.AdvisorUserId);
            _notifier.Notify(s.UserId, "Advisor assigned", "You have a new academic advisor. See the Advising tab for details.");
        }
        if (students.Count > 0)
            _notifier.Notify(r.AdvisorUserId, "New advisees", $"{students.Count} student(s) were added to your advisee list.");
        await _db.SaveChangesAsync(ct);
        return students.Count;
    }

    public async Task<List<AdviseeDto>> Handle(GetAdviseesQuery r, CancellationToken ct)
    {
        var list = await _db.Students.AsNoTracking().Include(s => s.User).Include(s => s.Program)
            .Where(s => s.AdvisorUserId == r.AdvisorUserId).OrderBy(s => s.User.LastName).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    private async Task<Student> LoadAdvisee(Guid advisorUserId, Guid studentId, CancellationToken ct)
    {
        var s = await _db.Students.AsNoTracking().Include(x => x.User).Include(x => x.Program)
                    .FirstOrDefaultAsync(x => x.Id == studentId, ct)
                ?? throw new KeyNotFoundException("Student not found.");
        if (s.AdvisorUserId != advisorUserId)
            throw new ForbiddenAccessException("This student is not your advisee.");
        return s;
    }

    private async Task<List<AdvisingNoteDto>> Notes(Guid studentId, bool onlyShared, CancellationToken ct)
    {
        var q = _db.AdvisingNotes.AsNoTracking().Where(n => n.StudentId == studentId);
        if (onlyShared) q = q.Where(n => n.VisibleToStudent);
        var notes = await q.OrderByDescending(n => n.CreatedAtUtc).Take(100).ToListAsync(ct);
        var authorIds = notes.Select(n => n.AuthorUserId).Distinct().ToList();
        var names = await _db.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, ct);
        return notes.Select(n => new AdvisingNoteDto(n.Id, n.Text, n.VisibleToStudent, names.GetValueOrDefault(n.AuthorUserId, "Advisor"), n.CreatedAtUtc)).ToList();
    }

    public async Task<AdviseeDetailDto> Handle(GetAdviseeDetailQuery r, CancellationToken ct)
    {
        var s = await LoadAdvisee(r.AdvisorUserId, r.StudentId, ct);
        var audit = await _mediator.Send(new GetDegreeAuditQuery(s.Id), ct);
        return new AdviseeDetailDto(ToDto(s), audit, await Notes(s.Id, false, ct));
    }

    public async Task<Guid> Handle(AddAdvisingNoteCommand r, CancellationToken ct)
    {
        var s = await LoadAdvisee(r.AdvisorUserId, r.StudentId, ct);
        var note = new AdvisingNote(s.Id, r.AdvisorUserId, r.Text, r.VisibleToStudent);
        _db.AdvisingNotes.Add(note);
        if (r.VisibleToStudent)
            _notifier.Notify(s.UserId, "New note from your advisor", r.Text.Length > 140 ? r.Text[..140] + "…" : r.Text);
        await _db.SaveChangesAsync(ct);
        return note.Id;
    }

    public async Task<StudentAdvisingDto> Handle(GetStudentAdvisingQuery r, CancellationToken ct)
    {
        var s = await _db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.StudentId, ct)
                ?? throw new KeyNotFoundException("Student not found.");
        AdvisorInfoDto? advisor = null;
        if (s.AdvisorUserId is Guid aid)
        {
            var f = await _db.FacultyProfiles.AsNoTracking().Include(x => x.User).FirstOrDefaultAsync(x => x.UserId == aid, ct);
            if (f != null) advisor = new AdvisorInfoDto(f.UserId, f.User.FullName, f.User.Email ?? "", f.Title, f.OfficeLocation);
        }
        return new StudentAdvisingDto(advisor, await Notes(s.Id, true, ct));
    }

    public async Task<List<AdvisorLookupDto>> Handle(ListAdvisorsQuery r, CancellationToken ct)
    {
        var counts = await _db.Students.AsNoTracking().Where(s => s.AdvisorUserId != null)
            .GroupBy(s => s.AdvisorUserId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.N, ct);
        var faculty = await _db.FacultyProfiles.AsNoTracking().Include(f => f.User).Include(f => f.Department)
            .OrderBy(f => f.User.LastName).ToListAsync(ct);
        return faculty.Select(f => new AdvisorLookupDto(f.UserId, f.User.FullName, f.Department.Name, counts.GetValueOrDefault(f.UserId))).ToList();
    }
}
