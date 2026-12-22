using SMS.Domain.Enums;

namespace SMS.Application.Common.Institution;

/// <summary>
/// Parts of the system that exist in only one kind of school (university-only or K-12-only). The portals receive the disabled list from
/// <c>GET /api/institution</c> and hide the matching pages; the server refuses the matching requests
/// (<see cref="RequiresFeatureAttribute"/>), so a hidden page cannot be reached by calling the API directly.
/// </summary>
public enum InstitutionFeature
{
    /// <summary>Students choose and drop their own courses (registration, available sections, add/drop).</summary>
    CourseRegistration = 1,
    Waitlist = 2,
    /// <summary>Approval to take more credits than the normal load.</summary>
    CreditOverload = 3,
    /// <summary>Course prerequisites checked at registration.</summary>
    Prerequisites = 4,
    /// <summary>Degree audit, programme requirements and graduation applications.</summary>
    DegreeAudit = 5,
    TransferCredit = 6,
    Advising = 7,
    CourseEvaluations = 8,
    /// <summary>The university transcript with letter grades and GPA (K-12 gets report cards instead).</summary>
    Transcript = 9,
    /// <summary>Probation, suspension and dismissal based on GPA.</summary>
    AcademicStanding = 10,
    /// <summary>Tuition charged per credit and billed per semester (K-12 bills a monthly fee per grade).</summary>
    PerCreditBilling = 11,

    /// <summary>K-12 only: school years, each grade's subjects, classes with homeroom teachers, placing pupils and the daily register.</summary>
    Classes = 12,

    /// <summary>K-12 only: marks made of assessments, semester results, report cards and year-end promotion.</summary>
    ReportCards = 13,

    /// <summary>University marks: continuous assessment out of 40 plus exam out of 60, letter grades, and the registrar publishing a semester's grades.</summary>
    LetterGrades = 14,

    /// <summary>K-12 only: a fixed monthly fee per grade plus a yearly registration fee, billed month by month, with late fees.</summary>
    MonthlyBilling = 15,

    /// <summary>K-12 only: the school office adds guardians and prints sign-in slips (pupils sign in by student ID, guardians by phone).</summary>
    SchoolSignIn = 16,
}

public static class InstitutionFeatures
{
    private static readonly IReadOnlySet<InstitutionFeature> UniversityOnly = new HashSet<InstitutionFeature>
    {
        InstitutionFeature.CourseRegistration,
        InstitutionFeature.Waitlist,
        InstitutionFeature.CreditOverload,
        InstitutionFeature.Prerequisites,
        InstitutionFeature.DegreeAudit,
        InstitutionFeature.TransferCredit,
        InstitutionFeature.Advising,
        InstitutionFeature.CourseEvaluations,
        InstitutionFeature.Transcript,
        InstitutionFeature.AcademicStanding,
        InstitutionFeature.PerCreditBilling,
        InstitutionFeature.LetterGrades,
    };

    private static readonly IReadOnlySet<InstitutionFeature> K12Only = new HashSet<InstitutionFeature>
    {
        InstitutionFeature.Classes,
        InstitutionFeature.ReportCards,
        InstitutionFeature.MonthlyBilling,
        InstitutionFeature.SchoolSignIn,
    };

    public static bool IsEnabled(InstitutionMode mode, InstitutionFeature feature) => mode switch
    {
        InstitutionMode.University => !K12Only.Contains(feature),
        InstitutionMode.K12 => !UniversityOnly.Contains(feature),
        _ => false
    };

    public static IReadOnlyList<InstitutionFeature> DisabledIn(InstitutionMode mode) =>
        Enum.GetValues<InstitutionFeature>().Where(f => !IsEnabled(mode, f)).ToList();
}

/// <summary>
/// Marks a MediatR request as belonging to a feature that some kinds of school do not have. Checked by
/// <see cref="Behaviors.InstitutionFeatureBehavior{TRequest,TResponse}"/> before validation or the handler run.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class RequiresFeatureAttribute : Attribute
{
    public RequiresFeatureAttribute(InstitutionFeature feature) => Feature = feature;
    public InstitutionFeature Feature { get; }
}
