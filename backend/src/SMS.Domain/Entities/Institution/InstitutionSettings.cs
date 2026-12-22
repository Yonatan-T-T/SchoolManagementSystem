using SMS.Domain.Common;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Institution;

/// <summary>
/// The one row of school-wide settings for this installation: whether it runs a university or a K-12 school, and the
/// K-12 choices each school makes for itself (see docs/k12-mode-design.md).
/// </summary>
public class InstitutionSettings : BaseEntity
{
    /// <summary>Fixed key: there is only ever one settings row, so two concurrent first starts cannot create two.</summary>
    public static readonly Guid SingletonId = new("5c4f0a1e-0000-4000-8000-000000000001");

    public const int LowestGrade = -2;   // KG 1
    public const int HighestGrade = 12;  // Grade 12
    public const int MaxSchoolNameLength = 150;

    public InstitutionMode Mode { get; private set; } = InstitutionMode.University;
    public string SchoolName { get; private set; } = string.Empty;

    /// <summary>K-12: pupils in this grade and above get their own sign-in; younger pupils are reached through guardians.</summary>
    public int PupilSignInFromGrade { get; private set; } = 7;

    /// <summary>K-12: the year average (out of 100) a pupil needs to be proposed for promotion.</summary>
    public decimal PromotionPassMark { get; private set; } = 50m;

    /// <summary>K-12: show each pupil's rank in class on the report card.</summary>
    public bool ShowClassRank { get; private set; } = true;

    /// <summary>K-12: withhold the report card while the family has an unpaid balance (financial hold).</summary>
    public bool HoldReportCardForUnpaidFees { get; private set; }

    /// <summary>Print Ethiopian-calendar dates next to Gregorian ones on report cards and documents.</summary>
    public bool ShowEthiopianCalendar { get; private set; } = true;

    private InstitutionSettings() { }

    public InstitutionSettings(InstitutionMode mode, string? schoolName = null)
    {
        Id = SingletonId;
        Mode = RequireKnown(mode);
        SchoolName = NormalizeName(schoolName);
    }

    /// <summary>
    /// The mode can only change while the school has no students: existing marks, enrolments and fees mean different
    /// things in each mode, so switching later would corrupt them.
    /// </summary>
    public void ChangeMode(InstitutionMode mode, bool schoolHasStudents)
    {
        RequireKnown(mode);
        if (mode == Mode) return;
        if (schoolHasStudents)
            throw new InvalidOperationException(
                "The school type cannot be changed after students have been added. It is chosen once, when the system is set up.");
        Mode = mode;
        MarkUpdated();
    }

    public void UpdatePreferences(
        string? schoolName,
        int pupilSignInFromGrade,
        decimal promotionPassMark,
        bool showClassRank,
        bool holdReportCardForUnpaidFees,
        bool showEthiopianCalendar)
    {
        if (pupilSignInFromGrade < LowestGrade || pupilSignInFromGrade > HighestGrade)
            throw new ArgumentOutOfRangeException(nameof(pupilSignInFromGrade), "The grade must be between KG 1 and Grade 12.");
        if (promotionPassMark < 0m || promotionPassMark > 100m)
            throw new ArgumentOutOfRangeException(nameof(promotionPassMark), "The pass mark must be between 0 and 100.");

        SchoolName = NormalizeName(schoolName);
        PupilSignInFromGrade = pupilSignInFromGrade;
        PromotionPassMark = Math.Round(promotionPassMark, 2);
        ShowClassRank = showClassRank;
        HoldReportCardForUnpaidFees = holdReportCardForUnpaidFees;
        ShowEthiopianCalendar = showEthiopianCalendar;
        MarkUpdated();
    }

    private static InstitutionMode RequireKnown(InstitutionMode mode) =>
        Enum.IsDefined(mode) ? mode : throw new ArgumentOutOfRangeException(nameof(mode), "Unknown school type.");

    private static string NormalizeName(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length > MaxSchoolNameLength)
            throw new ArgumentException($"The school name can be at most {MaxSchoolNameLength} characters.", nameof(name));
        return trimmed;
    }
}
