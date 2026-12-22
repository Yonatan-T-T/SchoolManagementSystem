using System.Security.Cryptography;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Auth;
using SMS.Application.Features.Guardians;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.SchoolAccounts;

// K-12 phase E: sign-in without email.
// - Pupils (from the grade the school sets) sign in with their student ID; guardians with their phone number or email.
// - The school office adds guardians (a young pupil cannot invite them) and prints sign-in slips: each slip carries a one-time
//   password that only lets the person choose their own password, and expires after two weeks.
// - Printing a new slip is also how the school resets a forgotten password. It works only for pupils' and guardians' accounts,
//   never staff, so the office cannot take over a staff account.
// - The one-time password is shown only in the reply that creates it; it is not stored in readable form or kept for replay.
// Every request here is refused in a university (InstitutionFeature.SchoolSignIn).

// ---------- DTOs ----------

public record SignInSlipDto(
    Guid UserId, string FullName, string Role, string Detail, List<string> SignInNames, string OneTimePassword, DateOnly ExpiresOn, string SchoolName);
public record GuardianAccountDto(Guid LinkId, Guid UserId, string FullName, string Relationship, string? Phone, string? Email, string Status, DateTime? LastSignInUtc);
public record PupilAccountDto(
    Guid StudentId, Guid UserId, string FullName, string StudentIdNumber, bool CanSignIn, string Status, DateTime? LastSignInUtc, List<GuardianAccountDto> Guardians);
public record ClassAccountsDto(Guid ClassGroupId, string ClassName, string SignInFromGrade, bool PupilsCanSignIn, List<PupilAccountDto> Pupils);
public record AddGuardianResultDto(Guid LinkId, Guid GuardianUserId, bool NewAccount, SignInSlipDto? Slip);

// ---------- Requests ----------

[RequiresFeature(InstitutionFeature.SchoolSignIn)]
public record GetClassAccountsQuery(Guid ClassGroupId) : IRequest<ClassAccountsDto>;

/// <summary>Adds a parent or guardian to a pupil. A new guardian account gets a sign-in slip; an existing one (a sibling's parent) is linked.</summary>
[RequiresFeature(InstitutionFeature.SchoolSignIn)]
public record AddGuardianCommand(
    Guid StudentId, string FirstName, string LastName, string Relationship, string? Phone, string? Email, Guid ActorUserId) : IRequest<AddGuardianResultDto>;

/// <summary>New sign-in slips (one-time passwords) for pupils and guardians: a first slip, or a reset of a forgotten password.</summary>
[RequiresFeature(InstitutionFeature.SchoolSignIn)]
public record IssueSignInSlipsCommand(List<Guid> UserIds) : IRequest<List<SignInSlipDto>>;

[RequiresFeature(InstitutionFeature.SchoolSignIn)]
public record RemoveGuardianCommand(Guid StudentId, Guid LinkId) : IRequest<Unit>;

public class AddGuardianValidator : AbstractValidator<AddGuardianCommand>
{
    public AddGuardianValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Relationship).NotEmpty().MaximumLength(50);
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Phone) || !string.IsNullOrWhiteSpace(x.Email))
            .WithName("Phone").WithMessage("Enter the guardian's phone number or email, so they can sign in.");
        RuleFor(x => x.Phone).Must(p => SignInNames.NormalizePhone(p) != null).When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Enter a phone number such as 0911 22 33 44 or +251 911 22 33 44.");
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

public class IssueSignInSlipsValidator : AbstractValidator<IssueSignInSlipsCommand>
{
    public IssueSignInSlipsValidator()
    {
        RuleFor(x => x.UserIds).NotEmpty().WithMessage("Choose who needs a sign-in slip.")
            .Must(u => u.Count <= 200).WithMessage("Print at most 200 slips at a time.");
    }
}

// ---------- Rules ----------

public static class SignInSlips
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);
    // No 0/O, 1/I/L: easy to read off paper and type.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Ten random characters printed as two groups ("K7QMP-4ZT29"), about 49 bits.</summary>
    public static string NewOneTimePassword()
    {
        Span<char> c = stackalloc char[10];
        for (int i = 0; i < c.Length; i++) c[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return $"{new string(c[..5])}-{new string(c[5..])}";
    }

    public static string Status(User u, DateTime now) =>
        u.MustChangePassword ? (u.TemporaryPasswordExpired(now) ? "SlipExpired" : "SlipIssued")
        : u.LastLoginAtUtc != null ? "Active" : "NoSignInYet";

    private static readonly UserRoleType[] FamilyRoles = { UserRoleType.Student, UserRoleType.Guardian };

    public static bool IsFamilyOnly(User u) => u.UserRoles.Count > 0 && u.UserRoles.All(ur => FamilyRoles.Contains(ur.Role.RoleType));
}

// ---------- Handlers ----------

public class SchoolAccountsHandlers :
    IRequestHandler<GetClassAccountsQuery, ClassAccountsDto>,
    IRequestHandler<AddGuardianCommand, AddGuardianResultDto>,
    IRequestHandler<IssueSignInSlipsCommand, List<SignInSlipDto>>,
    IRequestHandler<RemoveGuardianCommand, Unit>
{
    private readonly ISMSDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IInstitutionSettingsProvider _institution;
    private readonly INotifier _notifier;

    public SchoolAccountsHandlers(ISMSDbContext db, IPasswordHasher hasher, IInstitutionSettingsProvider institution, INotifier notifier)
    {
        _db = db;
        _hasher = hasher;
        _institution = institution;
        _notifier = notifier;
    }

    public async Task<ClassAccountsDto> Handle(GetClassAccountsQuery request, CancellationToken ct)
    {
        var settings = await _institution.GetAsync(ct);
        var cls = await _db.ClassGroups.AsNoTracking().Include(c => c.Grade).FirstOrDefaultAsync(c => c.Id == request.ClassGroupId, ct)
                  ?? throw new KeyNotFoundException("Class not found.");
        var now = DateTime.UtcNow;

        var pupils = await _db.Students.AsNoTracking().Include(s => s.User)
            .Where(s => _db.ClassGroupMembers.Any(m => m.StudentId == s.Id && m.ClassGroupId == cls.Id && m.LeftOn == null))
            .ToListAsync(ct);
        var ids = pupils.Select(p => p.Id).ToList();
        var links = await _db.GuardianLinks.AsNoTracking().Where(l => ids.Contains(l.StudentId) && l.IsActive).OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);
        var guardianIds = links.Select(l => l.GuardianUserId).Distinct().ToList();
        var guardians = await _db.Users.AsNoTracking().Where(u => guardianIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);

        bool canSignIn = (cls.Grade.GradeOrder ?? 0) >= settings.PupilSignInFromGrade;
        var rows = pupils.OrderBy(p => p.User.FirstName).ThenBy(p => p.User.LastName).Select(p => new PupilAccountDto(
            p.Id, p.UserId, p.User.FullName, p.StudentIdNumber, canSignIn,
            canSignIn ? SignInSlips.Status(p.User, now) : "NoOwnSignIn", p.User.LastLoginAtUtc,
            links.Where(l => l.StudentId == p.Id).Select(l =>
            {
                var g = guardians[l.GuardianUserId];
                return new GuardianAccountDto(l.Id, g.Id, g.FullName, l.Relationship, g.Username, g.Email, SignInSlips.Status(g, now), g.LastLoginAtUtc);
            }).ToList())).ToList();

        return new ClassAccountsDto(cls.Id, $"{cls.Grade.Name} {cls.Name}", PupilSignInRule.GradeLabel(settings.PupilSignInFromGrade), canSignIn, rows);
    }

    public async Task<AddGuardianResultDto> Handle(AddGuardianCommand r, CancellationToken ct)
    {
        var student = await _db.Students.Include(s => s.User).FirstOrDefaultAsync(s => s.Id == r.StudentId, ct)
                      ?? throw new KeyNotFoundException("Pupil not found.");
        if (await _db.GuardianLinks.CountAsync(l => l.StudentId == student.Id && l.IsActive, ct) >= GuardianAccess.MaxGuardiansPerStudent)
            throw new InvalidOperationException($"A pupil can have at most {GuardianAccess.MaxGuardiansPerStudent} guardians.");

        string? phone = SignInNames.NormalizePhone(r.Phone);
        string? email = string.IsNullOrWhiteSpace(r.Email) ? null : r.Email.Trim().ToLowerInvariant();
        var users = _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role);
        var byPhone = phone == null ? null : await users.FirstOrDefaultAsync(u => u.Username == phone, ct);
        var byEmail = email == null ? null : await users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (byPhone != null && byEmail != null && byPhone.Id != byEmail.Id)
            throw new InvalidOperationException("That phone number and that email belong to two different accounts.");

        var user = byPhone ?? byEmail;
        bool created = false;
        if (user != null)
        {
            // Never widen a pupil's or staff member's account into a guardian one.
            if (!user.UserRoles.Any() || user.UserRoles.Any(ur => ur.Role.RoleType != UserRoleType.Guardian))
                throw new InvalidOperationException("That phone number or email already belongs to a pupil or staff account and cannot be used for a guardian.");
            if (user.Username == null && phone != null) user.SetUsername(phone);
            if (user.Email == null && email != null) user.SetEmail(email);
        }
        else
        {
            var role = await _db.Roles.FirstOrDefaultAsync(x => x.RoleType == UserRoleType.Guardian, ct);
            if (role == null)
            {
                role = new Role(UserRoleType.Guardian, "Parent or guardian with read-only access to linked students");
                _db.Roles.Add(role);
            }
            // Nobody can sign in with this; the slip below replaces it with a one-time password.
            string unusable = _hasher.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
            user = new User(email, unusable, r.FirstName.Trim(), r.LastName.Trim(), r.Phone?.Trim());
            user.SetUsername(phone);
            _db.Users.Add(user);
            var link0 = new UserRole(user.Id, role.Id);
            _db.UserRoles.Add(link0);
            user.UserRoles.Add(link0);
            created = true;
        }

        if (await _db.GuardianLinks.AnyAsync(l => l.GuardianUserId == user.Id && l.StudentId == student.Id && l.IsActive, ct))
            throw new InvalidOperationException("That person is already a guardian of this pupil.");

        var link = new GuardianLink(user.Id, student.Id, r.Relationship.Trim(), r.ActorUserId);
        _db.GuardianLinks.Add(link);
        if (!created) _notifier.Notify(user.Id, "Access granted", $"You can now see {student.User.FullName}'s school record.");
        await _db.SaveChangesAsync(ct);

        SignInSlipDto? slip = null;
        if (created) slip = (await IssueAsync(new[] { user.Id }, ct)).Single();
        return new AddGuardianResultDto(link.Id, user.Id, created, slip);
    }

    public Task<List<SignInSlipDto>> Handle(IssueSignInSlipsCommand request, CancellationToken ct) => IssueAsync(request.UserIds.Distinct().ToList(), ct);

    private async Task<List<SignInSlipDto>> IssueAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        var settings = await _institution.GetAsync(ct);
        var now = DateTime.UtcNow;
        var users = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).Include(u => u.RefreshTokens)
            .Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        if (users.Count != userIds.Count) throw new KeyNotFoundException("One of the accounts was not found.");

        // The school office resets pupils' and guardians' passwords only, never a staff account's.
        if (users.Any(u => !SignInSlips.IsFamilyOnly(u)))
            throw new ForbiddenAccessException("The school office can print sign-in slips only for pupils and guardians.");

        var pupils = await _db.Students.AsNoTracking().Include(s => s.Program)
            .Where(s => userIds.Contains(s.UserId)).ToDictionaryAsync(s => s.UserId, ct);
        var pupilIds = pupils.Values.Select(p => p.Id).ToList();
        var classes = (await _db.ClassGroupMembers.AsNoTracking()
            .Where(m => pupilIds.Contains(m.StudentId) && m.LeftOn == null)
            .OrderByDescending(m => m.JoinedOn)
            .Select(m => new { m.StudentId, Name = m.ClassGroup.Grade.Name + " " + m.ClassGroup.Name }).ToListAsync(ct))
            .GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g => g.First().Name);
        var children = (await (from l in _db.GuardianLinks.AsNoTracking()
                               join st in _db.Students on l.StudentId equals st.Id
                               where userIds.Contains(l.GuardianUserId) && l.IsActive
                               select new { l.GuardianUserId, st.User.FirstName, st.User.LastName }).ToListAsync(ct))
            .ToLookup(x => x.GuardianUserId, x => $"{x.FirstName} {x.LastName}");

        var slips = new List<SignInSlipDto>();
        var expires = now.Add(SignInSlips.Lifetime);
        foreach (var u in users.OrderBy(x => userIds.ToList().IndexOf(x.Id)))
        {
            string role, detail;
            var names = new List<string>();
            if (pupils.TryGetValue(u.Id, out var pupil))
            {
                int order = pupil.Program.GradeOrder ?? 0;
                if (order < settings.PupilSignInFromGrade)
                    throw new InvalidOperationException(
                        $"{u.FullName} is in {pupil.Program.Name}. Pupils below {PupilSignInRule.GradeLabel(settings.PupilSignInFromGrade)} have no sign-in of their own; give their guardian a slip instead.");
                role = "Pupil";
                detail = classes.TryGetValue(pupil.Id, out var c) ? c : pupil.Program.Name;
                names.Add(pupil.StudentIdNumber);
            }
            else
            {
                if (u.Username == null && u.Email == null)
                    throw new InvalidOperationException($"{u.FullName} has no phone number or email to sign in with. Add one first.");
                role = "Guardian";
                var kids = children[u.Id].ToList();
                detail = kids.Count > 0 ? $"Guardian of {string.Join(", ", kids)}" : "Guardian";
                if (u.Username != null) names.Add(u.Username);
            }
            if (u.Email != null) names.Add(u.Email);

            string otp = SignInSlips.NewOneTimePassword();
            u.SetTemporaryPassword(_hasher.HashPassword(SignInNames.NormalizeOneTimePassword(otp)), expires);
            // Every device still signed in with the old password is signed out.
            foreach (var t in u.RefreshTokens.Where(t => t.IsActive)) t.Revoke("Sign-in slip issued by the school");
            slips.Add(new SignInSlipDto(u.Id, u.FullName, role, detail, names, otp, DateOnly.FromDateTime(expires), settings.SchoolName));
        }

        await _db.SaveChangesAsync(ct);
        return slips;
    }

    public async Task<Unit> Handle(RemoveGuardianCommand request, CancellationToken ct)
    {
        var link = await _db.GuardianLinks.FirstOrDefaultAsync(l => l.Id == request.LinkId && l.StudentId == request.StudentId && l.IsActive, ct)
                   ?? throw new KeyNotFoundException("Guardian not found.");
        link.Revoke();
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
