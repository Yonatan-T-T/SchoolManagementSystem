using SMS.Domain.Common;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Academics;

public class AcademicCalendarYear : BaseEntity
{
    public string Name { get; private set; } = string.Empty; // e.g. "2026-2027"
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public bool IsActive { get; private set; }

    public ICollection<Semester> Semesters { get; private set; } = new List<Semester>();

    private AcademicCalendarYear() { }

    public AcademicCalendarYear(string name, DateOnly startDate, DateOnly endDate, bool isActive = false)
    {
        Name = name.Trim();
        StartDate = startDate;
        EndDate = endDate;
        IsActive = isActive;
    }

    public void SetActive(bool active)
    {
        IsActive = active;
        MarkUpdated();
    }
}

public class Semester : BaseEntity
{
    public Guid AcademicCalendarYearId { get; private set; }
    public AcademicCalendarYear AcademicCalendarYear { get; private set; } = null!;

    public string Name { get; private set; } = string.Empty; // e.g. "Fall 2026"
    public SemesterTerm Term { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }

    public DateTime RegistrationStartDateUtc { get; private set; }
    public DateTime RegistrationEndDateUtc { get; private set; }
    public DateTime AddDropDeadlineUtc { get; private set; }
    public DateTime GradeSubmissionDeadlineUtc { get; private set; }
    public bool IsCurrent { get; private set; }

    public ICollection<CourseSection> Sections { get; private set; } = new List<CourseSection>();

    private Semester() { }

    public Semester(
        Guid academicCalendarYearId,
        string name,
        SemesterTerm term,
        DateOnly startDate,
        DateOnly endDate,
        DateTime registrationStartDateUtc,
        DateTime registrationEndDateUtc,
        DateTime addDropDeadlineUtc,
        DateTime gradeSubmissionDeadlineUtc,
        bool isCurrent = false)
    {
        AcademicCalendarYearId = academicCalendarYearId;
        Name = name.Trim();
        Term = term;
        StartDate = startDate;
        EndDate = endDate;
        RegistrationStartDateUtc = registrationStartDateUtc;
        RegistrationEndDateUtc = registrationEndDateUtc;
        AddDropDeadlineUtc = addDropDeadlineUtc;
        GradeSubmissionDeadlineUtc = gradeSubmissionDeadlineUtc;
        IsCurrent = isCurrent;
    }

    public bool IsRegistrationOpen(DateTime currentUtc) =>
        currentUtc >= RegistrationStartDateUtc && currentUtc <= RegistrationEndDateUtc;

    public bool IsAddDropOpen(DateTime currentUtc) =>
        currentUtc >= RegistrationStartDateUtc && currentUtc <= AddDropDeadlineUtc;

    public bool IsGradeSubmissionOpen(DateTime currentUtc) =>
        currentUtc <= GradeSubmissionDeadlineUtc;

    public void SetCurrent(bool isCurrent)
    {
        IsCurrent = isCurrent;
        MarkUpdated();
    }

    public void UpdateDeadlines(
        DateTime registrationStart,
        DateTime registrationEnd,
        DateTime addDropDeadline,
        DateTime gradeDeadline)
    {
        RegistrationStartDateUtc = registrationStart;
        RegistrationEndDateUtc = registrationEnd;
        AddDropDeadlineUtc = addDropDeadline;
        GradeSubmissionDeadlineUtc = gradeDeadline;
        MarkUpdated();
    }
}
