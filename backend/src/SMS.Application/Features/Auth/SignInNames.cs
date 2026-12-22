using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Auth;

/// <summary>
/// What a person types to sign in: an email address, a pupil's student ID (letters and digits, "STU-2026-0701") or a guardian's
/// phone number (digits only, in any common Ethiopian format). K-12 phase E.
/// </summary>
public static class SignInNames
{
    public enum Kind { Email, StudentId, Phone }

    public static (Kind Kind, string Value) Classify(string? identifier)
    {
        string raw = (identifier ?? string.Empty).Trim();
        if (raw.Contains('@')) return (Kind.Email, raw.ToLowerInvariant());
        if (raw.Any(char.IsLetter)) return (Kind.StudentId, raw.ToUpperInvariant());
        return (Kind.Phone, NormalizePhone(raw) ?? raw);
    }

    /// <summary>
    /// "0911 22 33 44", "911223344", "+251-911-223344" and "251911223344" all become "+251911223344". Other international numbers
    /// keep their digits with a leading "+". Null when the text is not a phone number.
    /// </summary>
    public static string? NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string s = raw.Trim();
        bool plus = s.StartsWith('+');
        var digits = new string(s.Where(char.IsDigit).ToArray());
        if (s.Any(c => !char.IsDigit(c) && c != '+' && c != ' ' && c != '-' && c != '(' && c != ')' && c != '.')) return null;
        if (!plus && digits.StartsWith("00")) { digits = digits[2..]; plus = true; }

        if (!plus)
        {
            if (digits.Length == 10 && digits[0] == '0') digits = "251" + digits[1..];
            else if (digits.Length == 9 && (digits[0] == '9' || digits[0] == '7')) digits = "251" + digits;
        }
        if (digits.StartsWith("251") && digits.Length != 12) return null;
        if (digits.Length < 8 || digits.Length > 15) return null;
        return "+" + digits;
    }

    /// <summary>
    /// A one-time password from a sign-in slip is printed in groups ("K7QMP-4ZT29"); it is checked without the dash or spaces and
    /// in capitals, so it can be typed either way.
    /// </summary>
    public static string NormalizeOneTimePassword(string? raw) =>
        new string((raw ?? string.Empty).Where(c => c != '-' && !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();

    /// <summary>The account a sign-in name belongs to, with its roles; null when there is none.</summary>
    public static async Task<User?> FindUserAsync(ISMSDbContext db, string? identifier, CancellationToken ct)
    {
        var (kind, value) = Classify(identifier);
        if (value.Length == 0) return null;
        IQueryable<User> users = db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role);

        switch (kind)
        {
            case Kind.Email:
                return await users.FirstOrDefaultAsync(u => u.Email == value, ct);
            case Kind.StudentId:
                var userId = await db.Students.AsNoTracking().Where(s => s.StudentIdNumber == value).Select(s => (Guid?)s.UserId).FirstOrDefaultAsync(ct);
                return userId.HasValue
                    ? await users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct)
                    : await users.FirstOrDefaultAsync(u => u.Username == value, ct);
            default:
                var byPhone = await users.FirstOrDefaultAsync(u => u.Username == value, ct);
                if (byPhone != null) return byPhone;
                // A school may use student IDs made of digits only.
                string asTyped = (identifier ?? string.Empty).Trim();
                var pupilUserId = await db.Students.AsNoTracking().Where(s => s.StudentIdNumber == asTyped).Select(s => (Guid?)s.UserId).FirstOrDefaultAsync(ct);
                return pupilUserId.HasValue ? await users.FirstOrDefaultAsync(u => u.Id == pupilUserId.Value, ct) : null;
        }
    }
}

public static class PupilSignInRule
{
    public static string GradeLabel(int order) => order <= 0 ? $"KG {order + 3}" : $"Grade {order}";

    /// <summary>
    /// In a school, pupils below the grade the school sets have no sign-in of their own (their guardians sign in). Returns the reason
    /// when this account is such a pupil, otherwise null.
    /// </summary>
    public static async Task<string?> BlockedReasonAsync(ISMSDbContext db, IInstitutionSettingsProvider? institution, User user, CancellationToken ct)
    {
        if (institution == null) return null;
        if (!user.UserRoles.Any(ur => ur.Role?.RoleType == UserRoleType.Student || ur.Role?.Name == "Student")) return null;
        var settings = await institution.GetAsync(ct);
        if (settings.Mode != InstitutionMode.K12) return null;

        var order = await db.Students.AsNoTracking().Where(s => s.UserId == user.Id).Select(s => s.Program.GradeOrder).FirstOrDefaultAsync(ct);
        if (order == null || order >= settings.PupilSignInFromGrade) return null;
        return $"Pupils below {GradeLabel(settings.PupilSignInFromGrade)} do not have their own sign-in. A parent or guardian signs in for them.";
    }
}
