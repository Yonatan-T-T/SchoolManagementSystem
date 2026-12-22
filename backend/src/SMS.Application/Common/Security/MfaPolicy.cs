using SMS.Domain.Enums;

namespace SMS.Application.Common.Security;

/// <summary>Which roles must have TOTP MFA enrolled before they may use privileged endpoints.</summary>
public static class MfaPolicy
{
    // Teachers are included because they post and change grades, often from shared classroom computers.
    // Students and guardians may enrol MFA but are not required to.
    private static readonly HashSet<string> MandatoryRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(UserRoleType.Teacher),
        nameof(UserRoleType.Registrar),
        nameof(UserRoleType.Secretary),
        nameof(UserRoleType.Cashier),
        nameof(UserRoleType.FinanceOfficer),
        nameof(UserRoleType.FinanceDirector),
        nameof(UserRoleType.DepartmentHead),
        nameof(UserRoleType.Dean),
        nameof(UserRoleType.AcademicVP),
        nameof(UserRoleType.SuperAdmin)
    };

    public static bool IsMandatoryFor(IEnumerable<string> roles) => roles.Any(MandatoryRoles.Contains);
}
