using SMS.Domain.Common;

namespace SMS.Domain.Entities.Academics;

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    Excused = 4
}

/// <summary>One student's attendance for one class session (section + calendar date).</summary>
public class AttendanceRecord : BaseEntity
{
    public Guid CourseSectionId { get; private set; }
    public Guid StudentId { get; private set; }
    public DateOnly SessionDate { get; private set; }
    public AttendanceStatus Status { get; private set; }
    public string? Note { get; private set; }
    public Guid MarkedByUserId { get; private set; }

    private AttendanceRecord() { }

    public AttendanceRecord(Guid courseSectionId, Guid studentId, DateOnly sessionDate, AttendanceStatus status, string? note, Guid markedByUserId)
    {
        CourseSectionId = courseSectionId;
        StudentId = studentId;
        SessionDate = sessionDate;
        Status = status;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkedByUserId = markedByUserId;
    }

    public void Update(AttendanceStatus status, string? note, Guid markedByUserId)
    {
        Status = status;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkedByUserId = markedByUserId;
        MarkUpdated();
    }
}
