using SMS.Application.Common;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Auth.Commands;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;
using ValidationException = SMS.Application.Common.Exceptions.ValidationException;

namespace SMS.Application.Features.Admin;

public record AdminUserDto(
    Guid Id, string? Email, string FullName, IReadOnlyList<string> Roles,
    bool IsActive, bool IsMfaEnabled, bool IsLockedOut, DateTime? LastLoginAtUtc,
    // A guardian's phone number (+251...) when they sign in with it instead of an email.
    string? Username = null);

public record DepartmentOptionDto(Guid Id, string Code, string Name);

public record ListUsersQuery(string? Search, PageRequest? Page = null) : IRequest<Paged<AdminUserDto>>;
public record ListDepartmentsQuery : IRequest<List<DepartmentOptionDto>>;

/// <summary>Creates a staff account with no usable password and emails a set-your-password link.</summary>
public record CreateStaffUserCommand(
    string Email, string FirstName, string LastName, List<UserRoleType> Roles,
    Guid? DepartmentId, string? Title) : IRequest<AdminUserDto>;

public record SetUserRolesCommand(Guid UserId, List<UserRoleType> Roles) : IRequest<AdminUserDto>;
public record SetUserActiveCommand(Guid UserId, bool Active) : IRequest<AdminUserDto>;
/// <summary>Clears a lockout, or removes a lost authenticator so the user can enrol a new one.</summary>
public record UnlockUserCommand(Guid UserId) : IRequest<AdminUserDto>;
public record ResetUserMfaCommand(Guid UserId) : IRequest<AdminUserDto>;

public static class StaffRules
{
    /// <summary>Students come in through admissions; everything else is a staff account an admin may grant.</summary>
    public static readonly UserRoleType[] Assignable =
    {
        UserRoleType.Teacher, UserRoleType.Registrar, UserRoleType.Secretary, UserRoleType.Cashier,
        UserRoleType.FinanceOfficer, UserRoleType.FinanceDirector, UserRoleType.DepartmentHead,
        UserRoleType.Dean, UserRoleType.AcademicVP, UserRoleType.SuperAdmin
    };

    public static readonly UserRoleType[] NeedFacultyProfile = { UserRoleType.Teacher, UserRoleType.DepartmentHead, UserRoleType.Dean };
}

public class CreateStaffUserValidator : AbstractValidator<CreateStaffUserCommand>
{
    public CreateStaffUserValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Roles).NotEmpty().Must(r => r.All(StaffRules.Assignable.Contains)).WithMessage("Students are admitted, not created here; choose staff roles only.");
        RuleFor(x => x.DepartmentId).NotNull().When(x => x.Roles.Any(StaffRules.NeedFacultyProfile.Contains))
            .WithMessage("Teaching roles need a department.");
    }
}

public class SetUserRolesValidator : AbstractValidator<SetUserRolesCommand>
{
    public SetUserRolesValidator()
    {
        RuleFor(x => x.Roles).NotEmpty().Must(r => r.All(StaffRules.Assignable.Contains)).WithMessage("Choose staff roles only.");
    }
}

public class AdminUserHandlers :
    IRequestHandler<ListUsersQuery, Paged<AdminUserDto>>,
    IRequestHandler<ListDepartmentsQuery, List<DepartmentOptionDto>>,
    IRequestHandler<CreateStaffUserCommand, AdminUserDto>,
    IRequestHandler<SetUserRolesCommand, AdminUserDto>,
    IRequestHandler<SetUserActiveCommand, AdminUserDto>,
    IRequestHandler<UnlockUserCommand, AdminUserDto>,
    IRequestHandler<ResetUserMfaCommand, AdminUserDto>
{
    private readonly ISMSDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly ICurrentUserService _current;
    private readonly IMediator _mediator;

    public AdminUserHandlers(ISMSDbContext db, IPasswordHasher hasher, ICurrentUserService current, IMediator mediator)
    {
        _db = db;
        _hasher = hasher;
        _current = current;
        _mediator = mediator;
    }

    private static AdminUserDto ToDto(User u, DateTime now) => new(
        u.Id, u.Email, u.FullName, u.UserRoles.Select(r => r.Role.Name).OrderBy(n => n).ToList(),
        u.IsActive, u.IsMfaEnabled, u.IsLockedOut(now), u.LastLoginAtUtc, u.Username);

    private IQueryable<User> Users => _db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role);

    private async Task<User> Find(Guid id, CancellationToken ct) =>
        await Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new KeyNotFoundException("User not found.");

    private async Task<int> OtherActiveSuperAdmins(Guid exceptUserId, CancellationToken ct) =>
        await _db.UserRoles.CountAsync(ur => ur.Role.RoleType == UserRoleType.SuperAdmin && ur.UserId != exceptUserId && ur.User.IsActive, ct);

    public async Task<Paged<AdminUserDto>> Handle(ListUsersQuery request, CancellationToken ct)
    {
        var q = Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string t = request.Search.Trim().ToLowerInvariant();
            q = q.Where(u => (u.Email != null && u.Email.Contains(t)) || (u.Username != null && u.Username.ToLower().Contains(t)) || u.FirstName.ToLower().Contains(t) || u.LastName.ToLower().Contains(t));
        }
        var now = DateTime.UtcNow;
        var page = await q.OrderBy(u => u.Email).ThenBy(u => u.Id).ToPagedAsync(request.Page, ct);
        return page.Map(u => ToDto(u, now));
    }

    public async Task<List<DepartmentOptionDto>> Handle(ListDepartmentsQuery request, CancellationToken ct) =>
        await _db.Departments.AsNoTracking().OrderBy(d => d.Name).Select(d => new DepartmentOptionDto(d.Id, d.Code, d.Name)).ToListAsync(ct);

    public async Task<AdminUserDto> Handle(CreateStaffUserCommand request, CancellationToken ct)
    {
        string email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ValidationException(new[] { new ValidationFailure(nameof(request.Email), "An account with this email already exists.") });

        var roles = await _db.Roles.ToListAsync(ct);
        var wanted = request.Roles.Distinct().ToList();
        if (wanted.Any(w => roles.All(r => r.RoleType != w)))
            throw new InvalidOperationException("A requested role has not been set up in this database.");

        // Nobody can sign in with this value; the person sets their own password from the emailed link.
        string unusable = _hasher.HashPassword(Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)));
        var user = new User(email, unusable, request.FirstName.Trim(), request.LastName.Trim());
        _db.Users.Add(user);
        foreach (var w in wanted)
            _db.UserRoles.Add(new UserRole(user.Id, roles.First(r => r.RoleType == w).Id));

        if (wanted.Any(StaffRules.NeedFacultyProfile.Contains))
        {
            if (!await _db.Departments.AnyAsync(d => d.Id == request.DepartmentId, ct))
                throw new ValidationException(new[] { new ValidationFailure(nameof(request.DepartmentId), "Department not found.") });
            _db.FacultyProfiles.Add(new FacultyProfile(user.Id, request.DepartmentId!.Value, string.IsNullOrWhiteSpace(request.Title) ? "Lecturer" : request.Title.Trim(), "TBA"));
        }

        await _db.SaveChangesAsync(ct);
        await _mediator.Send(new RequestPasswordResetCommand(email), ct); // emails the set-password link
        return ToDto(await Find(user.Id, ct), DateTime.UtcNow);
    }

    public async Task<AdminUserDto> Handle(SetUserRolesCommand request, CancellationToken ct)
    {
        var user = await Find(request.UserId, ct);
        var wanted = request.Roles.Distinct().ToList();
        bool hadSuper = user.UserRoles.Any(r => r.Role.RoleType == UserRoleType.SuperAdmin);

        if (user.UserRoles.Any(r => r.Role.RoleType == UserRoleType.Student))
            throw new InvalidOperationException("Student accounts are managed through admissions.");
        if (hadSuper && !wanted.Contains(UserRoleType.SuperAdmin))
        {
            if (user.Id == _current.UserId) throw new InvalidOperationException("You cannot remove your own SuperAdmin role.");
            if (await OtherActiveSuperAdmins(user.Id, ct) == 0) throw new InvalidOperationException("There must always be one active SuperAdmin.");
        }

        var roles = await _db.Roles.ToListAsync(ct);
        foreach (var existing in user.UserRoles.Where(r => !wanted.Contains(r.Role.RoleType)).ToList())
            _db.UserRoles.Remove(existing);
        foreach (var w in wanted.Where(w => user.UserRoles.All(r => r.Role.RoleType != w)))
            _db.UserRoles.Add(new UserRole(user.Id, roles.First(r => r.RoleType == w).Id));

        // Role changes must not outlive existing sessions: tokens carry the old roles.
        foreach (var t in await _db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync(ct))
            t.Revoke("Roles changed by administrator");

        await _db.SaveChangesAsync(ct);
        return ToDto(await Find(user.Id, ct), DateTime.UtcNow);
    }

    public async Task<AdminUserDto> Handle(SetUserActiveCommand request, CancellationToken ct)
    {
        var user = await Find(request.UserId, ct);
        if (!request.Active)
        {
            if (user.Id == _current.UserId) throw new InvalidOperationException("You cannot deactivate your own account.");
            if (user.UserRoles.Any(r => r.Role.RoleType == UserRoleType.SuperAdmin) && await OtherActiveSuperAdmins(user.Id, ct) == 0)
                throw new InvalidOperationException("There must always be one active SuperAdmin.");
            foreach (var t in await _db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync(ct))
                t.Revoke("Account deactivated");
        }
        user.SetActive(request.Active);
        await _db.SaveChangesAsync(ct);
        return ToDto(user, DateTime.UtcNow);
    }

    public async Task<AdminUserDto> Handle(UnlockUserCommand request, CancellationToken ct)
    {
        var user = await Find(request.UserId, ct);
        user.RegisterSuccessfulLogin(user.LastLoginAtUtc ?? DateTime.UtcNow); // zeroes the counter and lockout, keeps the last-login time
        await _db.SaveChangesAsync(ct);
        return ToDto(user, DateTime.UtcNow);
    }

    public async Task<AdminUserDto> Handle(ResetUserMfaCommand request, CancellationToken ct)
    {
        var user = await Find(request.UserId, ct);
        user.DisableMfa();
        foreach (var t in await _db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync(ct))
            t.Revoke("MFA reset by administrator");
        await _db.SaveChangesAsync(ct);
        return ToDto(user, DateTime.UtcNow);
    }
}
