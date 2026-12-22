using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Auth.Commands;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Guardians;

public record GuardianDto(Guid LinkId, Guid UserId, string FullName, string? Email, string Relationship, DateTime LinkedAtUtc, string? PhoneSignIn = null);
public record ChildDto(Guid StudentId, string StudentIdNumber, string FullName, string ProgramName, string Standing,
    decimal CumulativeGpa, bool HasHold, string Relationship);

public record InviteGuardianCommand(Guid StudentId, Guid ActorUserId, string Email, string FirstName, string LastName, string Relationship) : IRequest<Guid>;
public record RevokeGuardianCommand(Guid StudentId, Guid LinkId) : IRequest<Unit>;
public record GetStudentGuardiansQuery(Guid StudentId) : IRequest<List<GuardianDto>>;
public record GetChildrenQuery(Guid GuardianUserId) : IRequest<List<ChildDto>>;

public static class GuardianAccess
{
    public const int MaxGuardiansPerStudent = 4;

    /// <summary>A guardian may only read students they are actively linked to.</summary>
    public static async Task EnsureLinked(ISMSDbContext db, Guid guardianUserId, Guid studentId, CancellationToken ct)
    {
        if (!await db.GuardianLinks.AnyAsync(l => l.GuardianUserId == guardianUserId && l.StudentId == studentId && l.IsActive, ct))
            throw new ForbiddenAccessException("You do not have access to this student's record.");
    }
}

public class InviteGuardianValidator : AbstractValidator<InviteGuardianCommand>
{
    public InviteGuardianValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Relationship).NotEmpty().MaximumLength(50);
    }
}

public class GuardianHandlers :
    IRequestHandler<InviteGuardianCommand, Guid>,
    IRequestHandler<RevokeGuardianCommand, Unit>,
    IRequestHandler<GetStudentGuardiansQuery, List<GuardianDto>>,
    IRequestHandler<GetChildrenQuery, List<ChildDto>>
{
    private readonly ISMSDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IMediator _mediator;
    private readonly INotifier _notifier;

    public GuardianHandlers(ISMSDbContext db, IPasswordHasher hasher, IMediator mediator, INotifier notifier)
    {
        _db = db;
        _hasher = hasher;
        _mediator = mediator;
        _notifier = notifier;
    }

    public async Task<Guid> Handle(InviteGuardianCommand r, CancellationToken ct)
    {
        var student = await _db.Students.Include(s => s.User).FirstOrDefaultAsync(s => s.Id == r.StudentId, ct)
                      ?? throw new KeyNotFoundException("Student not found.");
        if (await _db.GuardianLinks.CountAsync(l => l.StudentId == student.Id && l.IsActive, ct) >= GuardianAccess.MaxGuardiansPerStudent)
            throw new InvalidOperationException($"A student can have at most {GuardianAccess.MaxGuardiansPerStudent} guardians.");

        string email = r.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).FirstOrDefaultAsync(u => u.Email == email, ct);
        bool created = false;

        if (user == null)
        {
            var role = await _db.Roles.FirstOrDefaultAsync(x => x.RoleType == UserRoleType.Guardian, ct);
            if (role == null)
            {
                role = new Role(UserRoleType.Guardian, "Parent or guardian with read-only access to linked students");
                _db.Roles.Add(role);
            }
            // Nobody can sign in with this value; the guardian sets their own password from the emailed link.
            string unusable = _hasher.HashPassword(Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)));
            user = new User(email, unusable, r.FirstName.Trim(), r.LastName.Trim());
            _db.Users.Add(user);
            _db.UserRoles.Add(new UserRole(user.Id, role.Id));
            created = true;
        }
        else if (!user.UserRoles.Any() || user.UserRoles.Any(ur => ur.Role.RoleType != UserRoleType.Guardian))
        {
            // Never widen a student's or staff member's account into a guardian one.
            throw new InvalidOperationException("That email already belongs to a student or staff account and cannot be used as a guardian.");
        }

        if (await _db.GuardianLinks.AnyAsync(l => l.GuardianUserId == user.Id && l.StudentId == student.Id && l.IsActive, ct))
            throw new InvalidOperationException("That person already has access.");

        var link = new GuardianLink(user.Id, student.Id, r.Relationship, r.ActorUserId);
        _db.GuardianLinks.Add(link);
        _notifier.Notify(user.Id, "Access granted", $"You can now view {student.User.FullName}'s academic record.");
        await _db.SaveChangesAsync(ct);

        if (created) await _mediator.Send(new RequestPasswordResetCommand(email), ct); // emails the set-password link
        return link.Id;
    }

    public async Task<Unit> Handle(RevokeGuardianCommand r, CancellationToken ct)
    {
        var link = await _db.GuardianLinks.FirstOrDefaultAsync(l => l.Id == r.LinkId && l.StudentId == r.StudentId && l.IsActive, ct)
                   ?? throw new KeyNotFoundException("Guardian access not found.");
        link.Revoke();
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<List<GuardianDto>> Handle(GetStudentGuardiansQuery r, CancellationToken ct)
    {
        var rows = await _db.GuardianLinks.AsNoTracking().Where(l => l.StudentId == r.StudentId && l.IsActive).OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);
        var ids = rows.Select(l => l.GuardianUserId).ToList();
        var users = await _db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
        return rows.Select(l => new GuardianDto(l.Id, l.GuardianUserId, users[l.GuardianUserId].FullName, users[l.GuardianUserId].Email, l.Relationship, l.CreatedAtUtc, users[l.GuardianUserId].Username)).ToList();
    }

    public async Task<List<ChildDto>> Handle(GetChildrenQuery r, CancellationToken ct)
    {
        var links = await _db.GuardianLinks.AsNoTracking().Where(l => l.GuardianUserId == r.GuardianUserId && l.IsActive).ToListAsync(ct);
        var ids = links.Select(l => l.StudentId).ToList();
        var students = await _db.Students.AsNoTracking().Include(s => s.User).Include(s => s.Program).Where(s => ids.Contains(s.Id)).ToListAsync(ct);
        return students.Select(s => new ChildDto(s.Id, s.StudentIdNumber, s.User.FullName, s.Program.Name, s.AcademicStanding.ToString(),
            s.CumulativeGpa, s.HasActiveFinancialHold || s.HasActiveAcademicHold, links.First(l => l.StudentId == s.Id).Relationship)).ToList();
    }
}
