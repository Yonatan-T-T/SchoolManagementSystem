using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Students;

public class Enrollment : BaseEntity, IConcurrencyAware
{
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public Guid CourseSectionId { get; private set; }
    public CourseSection CourseSection { get; private set; } = null!;

    public Guid SemesterId { get; private set; }
    public Semester Semester { get; private set; } = null!;

    public DateTime EnrollmentDateUtc { get; private set; } = DateTime.UtcNow;
    public EnrollmentStatus Status { get; private set; } = EnrollmentStatus.Enrolled;
    public DateTime? DroppedAtUtc { get; private set; }
    public string? DropReason { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    public GradeRecord? GradeRecord { get; private set; }

    private Enrollment() { }

    public Enrollment(Guid studentId, Guid courseSectionId, Guid semesterId)
    {
        StudentId = studentId;
        CourseSectionId = courseSectionId;
        SemesterId = semesterId;
        EnrollmentDateUtc = DateTime.UtcNow;
        Status = EnrollmentStatus.Enrolled;
    }

    public void Drop(string reason)
    {
        if (Status != EnrollmentStatus.Enrolled)
            throw new InvalidOperationException($"Cannot drop enrollment with status {Status}.");

        Status = EnrollmentStatus.Dropped;
        DroppedAtUtc = DateTime.UtcNow;
        DropReason = reason.Trim();
        MarkUpdated();
    }

    /// <summary>A student who dropped a section and registers for it again gets the same enrollment back (one row per student and section).</summary>
    public void Reactivate()
    {
        if (Status != EnrollmentStatus.Dropped && Status != EnrollmentStatus.Withdrawn)
            throw new InvalidOperationException($"Cannot re-enroll from status {Status}.");

        Status = EnrollmentStatus.Enrolled;
        EnrollmentDateUtc = DateTime.UtcNow;
        DroppedAtUtc = null;
        DropReason = null;
        MarkUpdated();
    }

    /// <summary>
    /// K-12: a pupil moved to another class of the same grade keeps this enrolment, and the marks on it, in the new
    /// class's subject class for the same subject and semester.
    /// </summary>
    public void MoveToSection(Guid courseSectionId)
    {
        if (Status != EnrollmentStatus.Enrolled)
            throw new InvalidOperationException($"Cannot move an enrollment with status {Status}.");
        CourseSectionId = courseSectionId;
        MarkUpdated();
    }

    public void Withdraw(string reason)
    {
        if (Status != EnrollmentStatus.Enrolled)
            throw new InvalidOperationException($"Cannot withdraw enrollment with status {Status}.");

        Status = EnrollmentStatus.Withdrawn;
        DroppedAtUtc = DateTime.UtcNow;
        DropReason = reason.Trim();
        MarkUpdated();
    }

    public void Complete(bool passed)
    {
        Status = passed ? EnrollmentStatus.Completed : EnrollmentStatus.Failed;
        MarkUpdated();
    }
}
