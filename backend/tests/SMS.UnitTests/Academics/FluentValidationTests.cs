using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.RegistrarPortal.Validators;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.StudentPortal.Validators;
using SMS.Domain.Enums;
using Xunit;

namespace SMS.UnitTests.Academics;

public class FluentValidationTests
{
    [Fact]
    public void AdmitStudentValidator_InvalidEmailAndWeakPassword_FailsValidation()
    {
        var validator = new AdmitStudentCommandValidator();
        var command = new AdmitStudentCommand(
            "John",
            "Doe",
            "not-an-email",
            "weak", // Too short, no upper, no symbol
            null,
            null,
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow));

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.Email));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.InitialPassword));
    }

    [Fact]
    public void CalendarValidator_EndDateBeforeStartDate_FailsValidation()
    {
        var validator = new ConfigureAcademicCalendarCommandValidator();
        var command = new ConfigureAcademicCalendarCommand(
            "2026-2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 6, 30),
            "Fall 2026",
            SemesterTerm.Fall,
            new DateOnly(2026, 12, 1), // Start after End
            new DateOnly(2026, 9, 1),  // End before Start
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(10),
            DateTime.UtcNow.AddDays(15),
            DateTime.UtcNow.AddDays(30));

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.SemesterEndDate));
    }

    [Fact]
    public void CreateCourseValidator_InvalidCredits_FailsValidation()
    {
        var validator = new CreateCourseCommandValidator();
        var command = new CreateCourseCommand(
            Guid.NewGuid(),
            "CS999",
            "Advanced Systems",
            "Description",
            0, // Invalid (must be between 1 and 6)
            3,
            0,
            false);

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.Credits));
    }

    [Fact]
    public void RegisterCoursesValidator_EmptySectionList_FailsValidation()
    {
        var validator = new RegisterCoursesCommandValidator();
        var command = new RegisterCoursesCommand(Guid.NewGuid(), []);

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.CourseSectionIds));
    }
}
