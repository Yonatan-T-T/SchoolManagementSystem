using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

/// <summary>A course every student of a program must pass to graduate. Credits beyond these are electives.</summary>
public class ProgramRequiredCourse : BaseEntity
{
    public Guid ProgramId { get; private set; }
    public Guid CourseId { get; private set; }

    private ProgramRequiredCourse() { }

    public ProgramRequiredCourse(Guid programId, Guid courseId)
    {
        ProgramId = programId;
        CourseId = courseId;
    }
}

public enum GraduationApplicationStatus
{
    Pending = 1,
    Rejected = 2,
    Conferred = 3,
    Withdrawn = 4
}

public class GraduationApplication : BaseEntity
{
    public Guid StudentId { get; private set; }
    public GraduationApplicationStatus Status { get; private set; } = GraduationApplicationStatus.Pending;
    public string? StudentNote { get; private set; }
    public string? DecisionNote { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }

    private GraduationApplication() { }

    public GraduationApplication(Guid studentId, string? studentNote)
    {
        StudentId = studentId;
        StudentNote = string.IsNullOrWhiteSpace(studentNote) ? null : studentNote.Trim();
    }

    public void Decide(GraduationApplicationStatus status, Guid reviewerUserId, string? note)
    {
        Status = status;
        ReviewedByUserId = reviewerUserId;
        ReviewedAtUtc = DateTime.UtcNow;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkUpdated();
    }

    public void Withdraw()
    {
        Status = GraduationApplicationStatus.Withdrawn;
        MarkUpdated();
    }
}
