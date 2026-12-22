using System.Text.RegularExpressions;
using SMS.Domain.Common;
using SMS.Domain.Entities.Security;

namespace SMS.Domain.Entities.Academics;

/// <summary>
/// K-12: one subject in a grade's curriculum (Grade 7 Mathematics, 5 periods a week). Every class of the grade takes it.
/// The subject itself is a <see cref="Course"/>, so teachers, coursework, exams and attendance work as they do for courses.
/// </summary>
public class GradeSubject : BaseEntity
{
    public const int MinPeriods = 1;
    public const int MaxPeriods = 15;

    public Guid ProgramId { get; private set; }
    public Program Grade { get; private set; } = null!;
    public Guid CourseId { get; private set; }
    public Course Course { get; private set; } = null!;
    public int PeriodsPerWeek { get; private set; }
    public int SortOrder { get; private set; }

    private GradeSubject() { }

    public GradeSubject(Guid gradeProgramId, Guid courseId, int periodsPerWeek, int sortOrder)
    {
        ProgramId = gradeProgramId;
        CourseId = courseId;
        SetPeriods(periodsPerWeek);
        SortOrder = sortOrder;
    }

    public void SetPeriods(int periodsPerWeek)
    {
        if (periodsPerWeek is < MinPeriods or > MaxPeriods)
            throw new ArgumentOutOfRangeException(nameof(periodsPerWeek), $"Periods per week must be between {MinPeriods} and {MaxPeriods}.");
        PeriodsPerWeek = periodsPerWeek;
        MarkUpdated();
    }
}

/// <summary>
/// K-12: a class of pupils for one school year (Grade 7 A), with a homeroom teacher and a room. Each of the grade's
/// subjects is taught to the class as a subject class: a <see cref="CourseSection"/> linked back to the class.
/// </summary>
public class ClassGroup : BaseEntity
{
    public const int MinCapacity = 1;
    public const int MaxCapacity = 120;
    private static readonly Regex NamePattern = new("^[A-Z0-9]{1,6}$", RegexOptions.Compiled);

    public Guid AcademicCalendarYearId { get; private set; }
    public AcademicCalendarYear Year { get; private set; } = null!;
    public Guid ProgramId { get; private set; }
    public Program Grade { get; private set; } = null!;

    /// <summary>The letter or short name within the grade: "A", "B".</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Grade and name together ("7A", "KG1A"): the section number of every subject class of this class.</summary>
    public string SectionCode { get; private set; } = string.Empty;

    public Guid? HomeroomTeacherUserId { get; private set; }
    public User? HomeroomTeacher { get; private set; }
    public string RoomNumber { get; private set; } = string.Empty;
    public int Capacity { get; private set; }

    public ICollection<ClassGroupMember> Members { get; private set; } = new List<ClassGroupMember>();

    private ClassGroup() { }

    public ClassGroup(Guid academicYearId, Program grade, string name, string roomNumber, int capacity, Guid? homeroomTeacherUserId)
    {
        if (!grade.IsGradeLevel || grade.GradeOrder is null)
            throw new ArgumentException("A class belongs to a grade (KG 1 to Grade 12).", nameof(grade));

        AcademicCalendarYearId = academicYearId;
        ProgramId = grade.Id;
        Name = NormaliseName(name);
        SectionCode = SectionCodeFor(grade.GradeOrder.Value, Name);
        Update(roomNumber, capacity, homeroomTeacherUserId);
    }

    public static string NormaliseName(string name)
    {
        var n = (name ?? string.Empty).Trim().ToUpperInvariant();
        if (!NamePattern.IsMatch(n))
            throw new ArgumentException("A class name is 1 to 6 letters or digits, for example \"A\" or \"B\".", nameof(name));
        return n;
    }

    public static bool IsValidName(string? name) => name != null && NamePattern.IsMatch(name.Trim().ToUpperInvariant());

    /// <summary>"7A" for Grade 7 A, "KG1A" for KG 1 A.</summary>
    public static string SectionCodeFor(int gradeOrder, string name) =>
        (gradeOrder <= 0 ? $"KG{gradeOrder + 3}" : gradeOrder.ToString()) + NormaliseName(name);

    public void Update(string roomNumber, int capacity, Guid? homeroomTeacherUserId)
    {
        if (capacity is < MinCapacity or > MaxCapacity)
            throw new ArgumentOutOfRangeException(nameof(capacity), $"Class size must be between {MinCapacity} and {MaxCapacity}.");
        RoomNumber = (roomNumber ?? string.Empty).Trim();
        Capacity = capacity;
        HomeroomTeacherUserId = homeroomTeacherUserId;
        MarkUpdated();
    }
}

/// <summary>A pupil's place in a class for a school year. A pupil is in at most one class per year at a time.</summary>
public class ClassGroupMember : BaseEntity
{
    public Guid ClassGroupId { get; private set; }
    public ClassGroup ClassGroup { get; private set; } = null!;
    public Guid StudentId { get; private set; }
    public SMS.Domain.Entities.Students.Student Student { get; private set; } = null!;

    /// <summary>Copied from the class so one active place per pupil per year can be enforced by the database.</summary>
    public Guid AcademicCalendarYearId { get; private set; }

    public DateOnly JoinedOn { get; private set; }
    public DateOnly? LeftOn { get; private set; }
    public string? LeaveReason { get; private set; }
    public bool IsActive => LeftOn is null;

    private ClassGroupMember() { }

    public ClassGroupMember(ClassGroup classGroup, Guid studentId, DateOnly joinedOn)
    {
        ClassGroupId = classGroup.Id;
        AcademicCalendarYearId = classGroup.AcademicCalendarYearId;
        StudentId = studentId;
        JoinedOn = joinedOn;
    }

    public void Leave(DateOnly on, string reason)
    {
        if (!IsActive) throw new InvalidOperationException("This pupil has already left the class.");
        LeftOn = on < JoinedOn ? JoinedOn : on;
        LeaveReason = reason.Trim();
        MarkUpdated();
    }
}

/// <summary>
/// K-12 daily register: one mark per pupil per school day, taken by the homeroom teacher. Subject teachers can still
/// take attendance per period with <see cref="AttendanceRecord"/>; this is the day's register that counts as days absent.
/// </summary>
public class DailyAttendanceRecord : BaseEntity
{
    public Guid ClassGroupId { get; private set; }
    public Guid StudentId { get; private set; }
    public DateOnly Date { get; private set; }
    public AttendanceStatus Status { get; private set; }
    public string? Note { get; private set; }
    public Guid MarkedByUserId { get; private set; }

    private DailyAttendanceRecord() { }

    public DailyAttendanceRecord(Guid classGroupId, Guid studentId, DateOnly date, AttendanceStatus status, string? note, Guid markedByUserId)
    {
        ClassGroupId = classGroupId;
        StudentId = studentId;
        Date = date;
        Set(status, note, markedByUserId);
    }

    /// <summary>Re-marking updates the day's mark; the class is updated too, for a pupil who moved class that day.</summary>
    public void Update(Guid classGroupId, AttendanceStatus status, string? note, Guid markedByUserId)
    {
        ClassGroupId = classGroupId;
        Set(status, note, markedByUserId);
        MarkUpdated();
    }

    private void Set(AttendanceStatus status, string? note, Guid markedByUserId)
    {
        Status = status;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkedByUserId = markedByUserId;
    }
}
