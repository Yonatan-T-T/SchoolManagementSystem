using SMS.Domain.Common;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Academics;

public class CourseSection : BaseEntity, IConcurrencyAware
{
    public Guid CourseId { get; private set; }
    public Course Course { get; private set; } = null!;

    public Guid SemesterId { get; private set; }
    public Semester Semester { get; private set; } = null!;

    public string SectionNumber { get; private set; } = string.Empty; // e.g. "01", "02"
    public Guid? InstructorId { get; private set; }
    public User? Instructor { get; private set; }

    public string RoomNumber { get; private set; } = string.Empty;
    public ScheduleDays ScheduleDays { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }

    public int MaxCapacity { get; private set; }
    public int CurrentEnrollment { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    private CourseSection() { }

    public CourseSection(
        Guid courseId,
        Guid semesterId,
        string sectionNumber,
        string roomNumber,
        ScheduleDays scheduleDays,
        TimeOnly startTime,
        TimeOnly endTime,
        int maxCapacity,
        Guid? instructorId = null)
    {
        if (endTime <= startTime)
            throw new ArgumentException("Section EndTime must be after StartTime.");

        CourseId = courseId;
        SemesterId = semesterId;
        SectionNumber = sectionNumber.Trim();
        RoomNumber = roomNumber.Trim();
        ScheduleDays = scheduleDays;
        StartTime = startTime;
        EndTime = endTime;
        MaxCapacity = maxCapacity;
        CurrentEnrollment = 0;
        InstructorId = instructorId;
    }

    public bool HasSeatsAvailable => CurrentEnrollment < MaxCapacity;

    public void IncrementEnrollment()
    {
        if (!HasSeatsAvailable)
            throw new InvalidOperationException($"Course section {SectionNumber} is at full capacity ({MaxCapacity}).");

        CurrentEnrollment++;
        MarkUpdated();
    }

    public void DecrementEnrollment()
    {
        if (CurrentEnrollment > 0)
        {
            CurrentEnrollment--;
            MarkUpdated();
        }
    }

    public bool HasTimeConflictWith(ScheduleDays days, TimeOnly start, TimeOnly end)
    {
        // Check if there is any overlapping day
        if ((ScheduleDays & days) == ScheduleDays.None)
            return false;

        // Overlap: StartA < EndB and StartB < EndA
        return StartTime < end && start < EndTime;
    }

    public void AssignInstructor(Guid? instructorId)
    {
        InstructorId = instructorId;
        MarkUpdated();
    }

    public void UpdateSchedule(string roomNumber, ScheduleDays days, TimeOnly start, TimeOnly end, int capacity)
    {
        if (end <= start)
            throw new ArgumentException("EndTime must be after StartTime.");

        RoomNumber = roomNumber.Trim();
        ScheduleDays = days;
        StartTime = start;
        EndTime = end;
        MaxCapacity = capacity;
        MarkUpdated();
    }
}
