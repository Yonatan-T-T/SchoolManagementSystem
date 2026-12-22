using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Students;

public class Student : BaseEntity, IConcurrencyAware
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;

    public string StudentIdNumber { get; private set; } = string.Empty; // e.g. "STU-2026-001"
    public Guid ProgramId { get; private set; }
    public Program Program { get; private set; } = null!;

    public Guid? CurrentSemesterId { get; private set; }
    public Semester? CurrentSemester { get; private set; }

    public DateOnly AdmissionDate { get; private set; }
    public AcademicStanding AcademicStanding { get; private set; } = AcademicStanding.GoodStanding;

    public decimal CurrentGpa { get; private set; } = 0.00m;
    public decimal CumulativeGpa { get; private set; } = 0.00m;
    public int TotalCreditsEarned { get; private set; } = 0;

    public bool HasActiveFinancialHold { get; private set; } = false;
    public bool HasActiveAcademicHold { get; private set; } = false;
    public DateOnly? GraduationDate { get; private set; }
    public Guid? AdvisorUserId { get; private set; }
    public bool IsGraduated => GraduationDate.HasValue;
    public byte[] RowVersion { get; set; } = [];

    public ICollection<Enrollment> Enrollments { get; private set; } = new List<Enrollment>();
    public ICollection<AcademicHold> AcademicHolds { get; private set; } = new List<AcademicHold>();

    private Student() { }

    public Student(
        Guid userId,
        string studentIdNumber,
        Guid programId,
        DateOnly admissionDate,
        Guid? currentSemesterId = null)
    {
        UserId = userId;
        StudentIdNumber = studentIdNumber.Trim().ToUpperInvariant();
        ProgramId = programId;
        AdmissionDate = admissionDate;
        CurrentSemesterId = currentSemesterId;
        AcademicStanding = AcademicStanding.GoodStanding;
        CurrentGpa = 0.00m;
        CumulativeGpa = 0.00m;
        TotalCreditsEarned = 0;
        HasActiveFinancialHold = false;
        HasActiveAcademicHold = false;
    }

    public bool CanRegisterCourses =>
        !IsGraduated &&
        !HasActiveFinancialHold &&
        !HasActiveAcademicHold &&
        AcademicStanding != AcademicStanding.Suspended &&
        AcademicStanding != AcademicStanding.Dismissed;

    public int MaxAllowedCredits
    {
        get
        {
            if (AcademicStanding == AcademicStanding.AcademicProbation)
                return 12; // Restricted load on probation
            if (CumulativeGpa >= 3.50m)
                return 21; // Dean's list overload permit
            return 18; // Standard full-time max load
        }
    }

    public int MinAllowedCredits => 9; // Full-time minimum credit floor

    public void UpdateGpa(decimal currentGpa, decimal cumulativeGpa, int creditsEarned)
    {
        CurrentGpa = Math.Round(currentGpa, 2);
        CumulativeGpa = Math.Round(cumulativeGpa, 2);
        TotalCreditsEarned = creditsEarned;

        // Auto-evaluate academic standing
        if (CumulativeGpa < 2.00m && AcademicStanding == AcademicStanding.GoodStanding)
        {
            AcademicStanding = AcademicStanding.AcademicProbation;
        }
        else if (CumulativeGpa >= 2.00m && AcademicStanding == AcademicProbationStatus())
        {
            AcademicStanding = AcademicStanding.GoodStanding;
        }

        MarkUpdated();
    }

    public void SetAdvisor(Guid? advisorUserId)
    {
        AdvisorUserId = advisorUserId;
        MarkUpdated();
    }

    /// <summary>K-12: a promoted pupil moves to the next grade (the grade is the pupil's programme).</summary>
    public void MoveToGrade(Guid programId)
    {
        ProgramId = programId;
        MarkUpdated();
    }

    public void Graduate(DateOnly date)
    {
        GraduationDate = date;
        MarkUpdated();
    }

    public void SetFinancialHold(bool active)
    {
        HasActiveFinancialHold = active;
        MarkUpdated();
    }

    public void SetAcademicHold(bool active)
    {
        HasActiveAcademicHold = active;
        MarkUpdated();
    }

    public void SetAcademicStanding(AcademicStanding standing)
    {
        AcademicStanding = standing;
        MarkUpdated();
    }

    public void SetCurrentSemester(Guid semesterId)
    {
        CurrentSemesterId = semesterId;
        MarkUpdated();
    }

    private static AcademicStanding AcademicProbationStatus() => AcademicStanding.AcademicProbation;
}

public class AcademicHold : BaseEntity
{
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public string Reason { get; private set; } = string.Empty;
    public Guid PlacedByUserId { get; private set; }
    public DateTime PlacedAtUtc { get; private set; } = DateTime.UtcNow;
    public Guid? ResolvedByUserId { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public bool IsActive { get; private set; } = true;

    private AcademicHold() { }

    public AcademicHold(Guid studentId, string reason, Guid placedByUserId)
    {
        StudentId = studentId;
        Reason = reason.Trim();
        PlacedByUserId = placedByUserId;
        PlacedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void Resolve(Guid resolvedByUserId)
    {
        ResolvedByUserId = resolvedByUserId;
        ResolvedAtUtc = DateTime.UtcNow;
        IsActive = false;
        MarkUpdated();
    }
}
