using SMS.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Domain.Entities.Students;

namespace SMS.Application.Features.Admissions;

public record ApplicationReceiptDto(string ReferenceNumber);
public record ApplicationStatusDto(string ReferenceNumber, string ApplicantName, string ProgramName, string Status, string? DecisionNote, DateTime SubmittedAtUtc);
public record AdmissionApplicationDto(
    Guid Id, string ReferenceNumber, string ApplicantName, string Email, string? PhoneNumber, DateOnly DateOfBirth,
    Guid ProgramId, string ProgramName, string PreviousSchool, decimal? PreviousGpa, string? Statement,
    string Status, string? DecisionNote, DateTime SubmittedAtUtc, DateTime? ReviewedAtUtc, Guid? StudentId);

public record SubmitApplicationCommand(
    string FirstName, string LastName, string Email, string? PhoneNumber, DateOnly DateOfBirth,
    Guid ProgramId, string PreviousSchool, decimal? PreviousGpa, string? Statement) : IRequest<ApplicationReceiptDto>;
public record CheckApplicationStatusQuery(string ReferenceNumber, string Email) : IRequest<ApplicationStatusDto>;
public record ListApplicationsQuery(string? Status, PageRequest? Page = null, Guid? Id = null) : IRequest<Paged<AdmissionApplicationDto>>;
public record DecideApplicationCommand(Guid ApplicationId, Guid ReviewerUserId, string Decision, string? Note) : IRequest<Unit>;
public record EnrollApplicantCommand(Guid ApplicationId, DateOnly AdmissionDate, Guid? CurrentSemesterId) : IRequest<Guid>;

public class SubmitApplicationValidator : AbstractValidator<SubmitApplicationCommand>
{
    public SubmitApplicationValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(150);
        RuleFor(x => x.PhoneNumber).MaximumLength(30);
        RuleFor(x => x.ProgramId).NotEmpty();
        RuleFor(x => x.PreviousSchool).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PreviousGpa).InclusiveBetween(0m, 4m).When(x => x.PreviousGpa.HasValue).WithMessage("GPA must be on a 0–4 scale.");
        RuleFor(x => x.Statement).MaximumLength(4000);
        RuleFor(x => x.DateOfBirth)
            .Must(d => d < DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-14)) && d > DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-100)))
            .WithMessage("Enter a valid date of birth.");
    }
}

public class DecideApplicationValidator : AbstractValidator<DecideApplicationCommand>
{
    public static readonly string[] Allowed = ["UnderReview", "Accepted", "Rejected"];
    public DecideApplicationValidator()
    {
        RuleFor(x => x.Decision).Must(d => Allowed.Contains(d)).WithMessage("Decision must be UnderReview, Accepted or Rejected.");
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.Note).NotEmpty().When(x => x.Decision == "Rejected").WithMessage("Give a reason when rejecting an application.");
    }
}

public class AdmissionHandlers :
    IRequestHandler<SubmitApplicationCommand, ApplicationReceiptDto>,
    IRequestHandler<CheckApplicationStatusQuery, ApplicationStatusDto>,
    IRequestHandler<ListApplicationsQuery, Paged<AdmissionApplicationDto>>,
    IRequestHandler<DecideApplicationCommand, Unit>,
    IRequestHandler<EnrollApplicantCommand, Guid>
{
    private readonly ISMSDbContext _db;
    private readonly IMediator _mediator;

    public AdmissionHandlers(ISMSDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    private static readonly AdmissionStatus[] Open = [AdmissionStatus.Submitted, AdmissionStatus.UnderReview, AdmissionStatus.Accepted];

    public async Task<ApplicationReceiptDto> Handle(SubmitApplicationCommand r, CancellationToken ct)
    {
        if (!await _db.Programs.AnyAsync(p => p.Id == r.ProgramId, ct))
            throw new KeyNotFoundException("Program not found.");

        string email = r.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            throw new InvalidOperationException("An account with this email already exists. Please sign in instead.");
        if (await _db.AdmissionApplications.AnyAsync(a => a.Email == email && Open.Contains(a.Status), ct))
            throw new InvalidOperationException("You already have an open application. Use your reference number to check its status.");

        string reference = "APP-" + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
        _db.AdmissionApplications.Add(new AdmissionApplication(reference, r.FirstName, r.LastName, email, r.PhoneNumber,
            r.DateOfBirth, r.ProgramId, r.PreviousSchool, r.PreviousGpa, r.Statement));
        await _db.SaveChangesAsync(ct);
        return new ApplicationReceiptDto(reference);
    }

    public async Task<ApplicationStatusDto> Handle(CheckApplicationStatusQuery r, CancellationToken ct)
    {
        string email = r.Email.Trim().ToLowerInvariant();
        string reference = r.ReferenceNumber.Trim().ToUpperInvariant();
        var a = await _db.AdmissionApplications.AsNoTracking().FirstOrDefaultAsync(x => x.ReferenceNumber == reference && x.Email == email, ct)
                ?? throw new KeyNotFoundException("No application matches that reference number and email.");
        var program = await _db.Programs.AsNoTracking().FirstAsync(p => p.Id == a.ProgramId, ct);
        return new ApplicationStatusDto(a.ReferenceNumber, $"{a.FirstName} {a.LastName}", program.Name, a.Status.ToString(), a.DecisionNote, a.CreatedAtUtc);
    }

    public async Task<Paged<AdmissionApplicationDto>> Handle(ListApplicationsQuery r, CancellationToken ct)
    {
        var q = _db.AdmissionApplications.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(r.Status) && Enum.TryParse<AdmissionStatus>(r.Status, true, out var st))
            q = q.Where(a => a.Status == st);
        if (r.Id != null) q = q.Where(a => a.Id == r.Id);
        var paged = await q.OrderByDescending(a => a.CreatedAtUtc).ThenBy(a => a.Id).ToPagedAsync(r.Page, ct);
        var apps = paged.Items;
        var programIds = apps.Select(a => a.ProgramId).Distinct().ToList();
        var programs = await _db.Programs.AsNoTracking().Where(p => programIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var dtos = apps.Select(a => new AdmissionApplicationDto(a.Id, a.ReferenceNumber, $"{a.FirstName} {a.LastName}", a.Email, a.PhoneNumber,
            a.DateOfBirth, a.ProgramId, programs.GetValueOrDefault(a.ProgramId, "—"), a.PreviousSchool, a.PreviousGpa, a.Statement,
            a.Status.ToString(), a.DecisionNote, a.CreatedAtUtc, a.ReviewedAtUtc, a.StudentId)).ToList();
        return new Paged<AdmissionApplicationDto>(dtos, paged.Total);
    }

    public async Task<Unit> Handle(DecideApplicationCommand r, CancellationToken ct)
    {
        var a = await _db.AdmissionApplications.FirstOrDefaultAsync(x => x.Id == r.ApplicationId, ct)
                ?? throw new KeyNotFoundException("Application not found.");
        if (a.Status is AdmissionStatus.Enrolled or AdmissionStatus.Withdrawn)
            throw new InvalidOperationException($"Application is already {a.Status}.");
        a.Decide(Enum.Parse<AdmissionStatus>(r.Decision), r.ReviewerUserId, r.Note);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    /// <summary>Creates the student account for an accepted applicant. The controller then emails the password-setup link.</summary>
    public async Task<Guid> Handle(EnrollApplicantCommand r, CancellationToken ct)
    {
        var a = await _db.AdmissionApplications.FirstOrDefaultAsync(x => x.Id == r.ApplicationId, ct)
                ?? throw new KeyNotFoundException("Application not found.");
        if (a.Status != AdmissionStatus.Accepted)
            throw new InvalidOperationException("Only accepted applications can be enrolled.");

        string throwaway = "Aa1!" + Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        var student = await _mediator.Send(new AdmitStudentCommand(a.FirstName, a.LastName, a.Email, throwaway,
            a.PhoneNumber, null, a.ProgramId, r.AdmissionDate, r.CurrentSemesterId), ct);

        // Re-load: the nested command saved on the same scoped context, so this entity is still tracked.
        a.MarkEnrolled(student.StudentId);
        await _db.SaveChangesAsync(ct);
        return student.StudentId;
    }
}
