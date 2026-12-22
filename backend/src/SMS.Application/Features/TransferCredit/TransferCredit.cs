using SMS.Application.Common.Institution;
using SMS.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Students;

namespace SMS.Application.Features.TransferCredit;

public record TransferCreditDto(
    Guid Id, Guid StudentId, string StudentName, string StudentIdNumber, string Institution,
    string ExternalCourseCode, string ExternalCourseTitle, int ExternalCredits, string? ExternalGrade,
    string Status, Guid? MappedCourseId, string? MappedCourseCode, int CreditsAwarded,
    string? StudentNote, string? DecisionNote, DateTime SubmittedAtUtc, DateTime? ReviewedAtUtc);

[RequiresFeature(InstitutionFeature.TransferCredit)]
public record SubmitTransferCreditCommand(
    Guid StudentId, string Institution, string ExternalCourseCode, string ExternalCourseTitle,
    int ExternalCredits, string? ExternalGrade, string? Note) : IRequest<Guid>;
[RequiresFeature(InstitutionFeature.TransferCredit)]
public record GetStudentTransferCreditsQuery(Guid StudentId) : IRequest<List<TransferCreditDto>>;
[RequiresFeature(InstitutionFeature.TransferCredit)]
public record ListTransferCreditsQuery(string? Status, PageRequest? Page = null) : IRequest<Paged<TransferCreditDto>>;
[RequiresFeature(InstitutionFeature.TransferCredit)]
public record ReviewTransferCreditCommand(Guid Id, Guid ReviewerUserId, bool Approve, Guid? MappedCourseId, int CreditsAwarded, string? Note) : IRequest<Unit>;

public class SubmitTransferCreditValidator : AbstractValidator<SubmitTransferCreditCommand>
{
    public SubmitTransferCreditValidator()
    {
        RuleFor(x => x.Institution).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ExternalCourseCode).NotEmpty().MaximumLength(30);
        RuleFor(x => x.ExternalCourseTitle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ExternalCredits).InclusiveBetween(1, 30);
        RuleFor(x => x.ExternalGrade).MaximumLength(10);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public class ReviewTransferCreditValidator : AbstractValidator<ReviewTransferCreditCommand>
{
    public ReviewTransferCreditValidator()
    {
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve).WithMessage("Give a reason when rejecting transfer credit.");
        RuleFor(x => x.CreditsAwarded).InclusiveBetween(1, 30).When(x => x.Approve).WithMessage("Credits awarded must be between 1 and 30.");
    }
}

public class TransferCreditHandlers :
    IRequestHandler<SubmitTransferCreditCommand, Guid>,
    IRequestHandler<GetStudentTransferCreditsQuery, List<TransferCreditDto>>,
    IRequestHandler<ListTransferCreditsQuery, Paged<TransferCreditDto>>,
    IRequestHandler<ReviewTransferCreditCommand, Unit>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;

    public TransferCreditHandlers(ISMSDbContext db, INotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    public async Task<Guid> Handle(SubmitTransferCreditCommand r, CancellationToken ct)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == r.StudentId, ct))
            throw new KeyNotFoundException("Student not found.");
        var t = new SMS.Domain.Entities.Students.TransferCredit(r.StudentId, r.Institution, r.ExternalCourseCode, r.ExternalCourseTitle,
            r.ExternalCredits, r.ExternalGrade, r.Note);
        _db.TransferCredits.Add(t);
        await _db.SaveChangesAsync(ct);
        return t.Id;
    }

    private async Task<Paged<TransferCreditDto>> Project(IQueryable<SMS.Domain.Entities.Students.TransferCredit> q, PageRequest? page, CancellationToken ct)
    {
        var paged = await q.AsNoTracking().OrderByDescending(t => t.CreatedAtUtc).ThenBy(t => t.Id).ToPagedAsync(page, ct);
        var rows = paged.Items;
        var studentIds = rows.Select(t => t.StudentId).Distinct().ToList();
        var students = await _db.Students.AsNoTracking().Include(s => s.User).Where(s => studentIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var courseIds = rows.Where(t => t.MappedCourseId != null).Select(t => t.MappedCourseId!.Value).Distinct().ToList();
        var codes = await _db.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, ct);
        var dtos = rows.Select(t => new TransferCreditDto(t.Id, t.StudentId, students[t.StudentId].User.FullName, students[t.StudentId].StudentIdNumber,
            t.Institution, t.ExternalCourseCode, t.ExternalCourseTitle, t.ExternalCredits, t.ExternalGrade, t.Status.ToString(),
            t.MappedCourseId, t.MappedCourseId == null ? null : codes.GetValueOrDefault(t.MappedCourseId.Value),
            t.CreditsAwarded, t.StudentNote, t.DecisionNote, t.CreatedAtUtc, t.ReviewedAtUtc)).ToList();
        return new Paged<TransferCreditDto>(dtos, paged.Total);
    }

    public async Task<List<TransferCreditDto>> Handle(GetStudentTransferCreditsQuery r, CancellationToken ct) =>
        (await Project(_db.TransferCredits.Where(t => t.StudentId == r.StudentId), new PageRequest(1, PageRequest.MaxSize), ct)).Items;

    public Task<Paged<TransferCreditDto>> Handle(ListTransferCreditsQuery r, CancellationToken ct)
    {
        var q = _db.TransferCredits.AsQueryable();
        if (!string.IsNullOrWhiteSpace(r.Status) && Enum.TryParse<TransferCreditStatus>(r.Status, true, out var st))
            q = q.Where(t => t.Status == st);
        return Project(q, r.Page, ct);
    }

    public async Task<Unit> Handle(ReviewTransferCreditCommand r, CancellationToken ct)
    {
        var t = await _db.TransferCredits.FirstOrDefaultAsync(x => x.Id == r.Id, ct)
                ?? throw new KeyNotFoundException("Transfer credit request not found.");
        if (t.Status != TransferCreditStatus.Pending)
            throw new InvalidOperationException($"This request is already {t.Status}.");
        var student = await _db.Students.Include(s => s.Program).FirstAsync(s => s.Id == t.StudentId, ct);

        if (r.Approve)
        {
            if (r.MappedCourseId.HasValue)
            {
                if (!await _db.Courses.AnyAsync(c => c.Id == r.MappedCourseId, ct))
                    throw new KeyNotFoundException("The mapped course does not exist.");
                if (await _db.TransferCredits.AnyAsync(x => x.StudentId == t.StudentId && x.Status == TransferCreditStatus.Approved && x.MappedCourseId == r.MappedCourseId, ct))
                    throw new InvalidOperationException("Transfer credit for that course has already been granted.");
            }

            // Policy: at most half of a program may be transferred in.
            int already = await _db.TransferCredits.Where(x => x.StudentId == t.StudentId && x.Status == TransferCreditStatus.Approved).SumAsync(x => x.CreditsAwarded, ct);
            int cap = student.Program.TotalCreditsRequired / 2;
            if (already + r.CreditsAwarded > cap)
                throw new InvalidOperationException($"Transfer credit is capped at {cap} credits for this program ({already} already granted).");

            t.Approve(r.ReviewerUserId, r.MappedCourseId, r.CreditsAwarded, r.Note);
            _notifier.Notify(student.UserId, "Transfer credit approved", $"{r.CreditsAwarded} credit(s) from {t.Institution} were added to your record.");
        }
        else
        {
            t.Reject(r.ReviewerUserId, r.Note!);
            _notifier.Notify(student.UserId, "Transfer credit declined", r.Note!);
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
