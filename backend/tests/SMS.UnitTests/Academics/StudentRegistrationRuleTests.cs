using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using Xunit;

namespace SMS.UnitTests.Academics;

public class StudentRegistrationRuleTests
{
    [Fact]
    public void CanRegisterCourses_WhenStudentHasFinancialHold_ReturnsFalse()
    {
        var student = new Student(Guid.NewGuid(), "STU-2026-0001", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        student.SetFinancialHold(true);

        Assert.True(student.HasActiveFinancialHold);
        Assert.False(student.CanRegisterCourses);
    }

    [Fact]
    public void CanRegisterCourses_WhenStudentHasAcademicHold_ReturnsFalse()
    {
        var student = new Student(Guid.NewGuid(), "STU-2026-0002", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        student.SetAcademicHold(true);

        Assert.True(student.HasActiveAcademicHold);
        Assert.False(student.CanRegisterCourses);
    }

    [Fact]
    public void CanRegisterCourses_WhenStudentSuspendedOrDismissed_ReturnsFalse()
    {
        var studentSuspended = new Student(Guid.NewGuid(), "STU-2026-0003", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        studentSuspended.SetAcademicStanding(AcademicStanding.Suspended);

        var studentDismissed = new Student(Guid.NewGuid(), "STU-2026-0004", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        studentDismissed.SetAcademicStanding(AcademicStanding.Dismissed);

        Assert.False(studentSuspended.CanRegisterCourses);
        Assert.False(studentDismissed.CanRegisterCourses);
    }

    [Fact]
    public void CourseSection_HasTimeConflictWith_DetectsOverlappingSchedules()
    {
        // Monday + Wednesday 09:00 - 10:30
        var section = new CourseSection(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "01",
            "LH-101",
            ScheduleDays.Monday | ScheduleDays.Wednesday,
            new TimeOnly(9, 0),
            new TimeOnly(10, 30),
            30);

        // Monday 10:00 - 11:30 (Overlap on Monday 10:00 - 10:30)
        bool hasConflict = section.HasTimeConflictWith(
            ScheduleDays.Monday,
            new TimeOnly(10, 0),
            new TimeOnly(11, 30));

        Assert.True(hasConflict);

        // Tuesday 09:00 - 10:30 (Different day, no conflict)
        bool tuesdayConflict = section.HasTimeConflictWith(
            ScheduleDays.Tuesday,
            new TimeOnly(9, 0),
            new TimeOnly(10, 30));

        Assert.False(tuesdayConflict);

        // Monday 11:00 - 12:30 (Same day, later time, no conflict)
        bool laterTimeConflict = section.HasTimeConflictWith(
            ScheduleDays.Monday,
            new TimeOnly(11, 0),
            new TimeOnly(12, 30));

        Assert.False(laterTimeConflict);
    }

    [Fact]
    public void CourseSection_CapacityManagement_EnforcesMaxCapacity()
    {
        var section = new CourseSection(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "01",
            "LH-102",
            ScheduleDays.Tuesday | ScheduleDays.Thursday,
            new TimeOnly(14, 0),
            new TimeOnly(15, 30),
            maxCapacity: 2);

        Assert.True(section.HasSeatsAvailable);
        Assert.Equal(0, section.CurrentEnrollment);

        section.IncrementEnrollment();
        Assert.Equal(1, section.CurrentEnrollment);
        Assert.True(section.HasSeatsAvailable);

        section.IncrementEnrollment();
        Assert.Equal(2, section.CurrentEnrollment);
        Assert.False(section.HasSeatsAvailable);

        // Exceeding capacity throws InvalidOperationException
        Assert.Throws<InvalidOperationException>(() => section.IncrementEnrollment());

        // Decrement frees seat
        section.DecrementEnrollment();
        Assert.Equal(1, section.CurrentEnrollment);
        Assert.True(section.HasSeatsAvailable);
    }
}
