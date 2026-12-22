using FluentValidation;
using SMS.Application.Features.RegistrarPortal.Commands;

namespace SMS.Application.Features.RegistrarPortal.Validators;

public class AdmitStudentCommandValidator : AbstractValidator<AdmitStudentCommand>
{
    public AdmitStudentCommandValidator()
    {
        // Required in a university (checked by the handler, which knows the school type); optional for a K-12 pupil.
        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(150)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(50);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(50);

        RuleFor(x => x.InitialPassword!)
            .MinimumLength(8).WithMessage("Initial password must be at least 8 characters long.")
            .Matches(@"[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches(@"[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches(@"[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches(@"[!@#$%^&*(),.?\"":{}|<>]").WithMessage("Password must contain at least one special character.")
            .When(x => !string.IsNullOrEmpty(x.InitialPassword));

        RuleFor(x => x.ProgramId)
            .NotEmpty().WithMessage("Program selection is required.");

        RuleFor(x => x.AdmissionDate)
            .NotEmpty().WithMessage("Admission date is required.")
            .LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6)))
            .WithMessage("Admission date cannot be more than 6 months in the future.");

        RuleFor(x => x.NationalId)
            .MaximumLength(50);

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(30);
    }
}

public class ConfigureAcademicCalendarCommandValidator : AbstractValidator<ConfigureAcademicCalendarCommand>
{
    public ConfigureAcademicCalendarCommandValidator()
    {
        RuleFor(x => x.AcademicYearName)
            .NotEmpty().WithMessage("Academic year name is required.")
            .MaximumLength(50);

        RuleFor(x => x.SemesterName)
            .NotEmpty().WithMessage("Semester name is required.")
            .MaximumLength(100);

        RuleFor(x => x.SemesterStartDate)
            .NotEmpty().WithMessage("Start date is required.");

        RuleFor(x => x.SemesterEndDate)
            .NotEmpty().WithMessage("End date is required.")
            .GreaterThan(x => x.SemesterStartDate).WithMessage("End date must be strictly after start date.");

        RuleFor(x => x.RegistrationStartDateUtc)
            .NotEmpty().WithMessage("Registration start timestamp is required.");

        RuleFor(x => x.RegistrationEndDateUtc)
            .NotEmpty().WithMessage("Registration end timestamp is required.")
            .GreaterThan(x => x.RegistrationStartDateUtc).WithMessage("Registration end must be after registration start.");

        RuleFor(x => x.AddDropDeadlineUtc)
            .NotEmpty().WithMessage("Add/Drop deadline is required.")
            .GreaterThan(x => x.RegistrationStartDateUtc).WithMessage("Add/Drop deadline must be after registration begins.");

        RuleFor(x => x.GradeSubmissionDeadlineUtc)
            .NotEmpty().WithMessage("Grade submission deadline is required.")
            .GreaterThan(x => x.AddDropDeadlineUtc).WithMessage("Grade submission deadline must be after Add/Drop deadline.");
    }
}

public class CreateCourseCommandValidator : AbstractValidator<CreateCourseCommand>
{
    public CreateCourseCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Course code is required.")
            .Length(3, 15).WithMessage("Course code must be between 3 and 15 characters.")
            .Matches(@"^[A-Z0-9\-]+$").WithMessage("Course code must consist of uppercase alphanumeric characters and hyphens.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Course title is required.")
            .Length(3, 150).WithMessage("Course title must be between 3 and 150 characters.");

        RuleFor(x => x.Credits)
            .InclusiveBetween(1, 6).WithMessage("Course credit hours must be between 1 and 6.");

        RuleFor(x => x.LectureHours)
            .GreaterThanOrEqualTo(0).WithMessage("Lecture hours cannot be negative.");

        RuleFor(x => x.LabHours)
            .GreaterThanOrEqualTo(0).WithMessage("Lab hours cannot be negative.");

        RuleFor(x => x.DepartmentId)
            .NotEmpty().WithMessage("Department ID is required.");
    }
}

public class ConfigureCoursePrerequisiteCommandValidator : AbstractValidator<ConfigureCoursePrerequisiteCommand>
{
    public ConfigureCoursePrerequisiteCommandValidator()
    {
        RuleFor(x => x.CourseId)
            .NotEmpty().WithMessage("Course ID is required.");

        RuleFor(x => x.PrerequisiteCourseId)
            .NotEmpty().WithMessage("Prerequisite course ID is required.")
            .NotEqual(x => x.CourseId).WithMessage("A course cannot be a prerequisite of itself.");

        RuleFor(x => x.MinimumGrade)
            .NotEmpty().WithMessage("Minimum grade is required.")
            .MaximumLength(5);
    }
}

public class CreateCourseSectionCommandValidator : AbstractValidator<CreateCourseSectionCommand>
{
    public CreateCourseSectionCommandValidator()
    {
        RuleFor(x => x.CourseId)
            .NotEmpty().WithMessage("Course ID is required.");

        RuleFor(x => x.SemesterId)
            .NotEmpty().WithMessage("Semester ID is required.");

        RuleFor(x => x.SectionNumber)
            .NotEmpty().WithMessage("Section number is required.")
            .MaximumLength(10);

        RuleFor(x => x.MaxCapacity)
            .InclusiveBetween(1, 500).WithMessage("Maximum capacity must be between 1 and 500 students.");

        RuleFor(x => x.RoomNumber)
            .NotEmpty().WithMessage("Room/Facility is required.")
            .MaximumLength(50);

        RuleFor(x => x.StartTime)
            .NotEmpty().WithMessage("Start time is required.");

        RuleFor(x => x.EndTime)
            .NotEmpty().WithMessage("End time is required.")
            .GreaterThan(x => x.StartTime).WithMessage("Section end time must be after start time.");
    }
}

public class ApplyAcademicHoldCommandValidator : AbstractValidator<ApplyAcademicHoldCommand>
{
    public ApplyAcademicHoldCommandValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Reason for academic hold is required.")
            .MinimumLength(5).WithMessage("Reason must be at least 5 characters.")
            .MaximumLength(500);
    }
}

public class ReleaseAcademicHoldCommandValidator : AbstractValidator<ReleaseAcademicHoldCommand>
{
    public ReleaseAcademicHoldCommandValidator()
    {
        RuleFor(x => x.HoldId)
            .NotEmpty().WithMessage("Hold ID is required.");

        RuleFor(x => x.ResolvedByUserId)
            .NotEmpty().WithMessage("Resolver user ID is required.");
    }
}

public class SetAcademicStandingCommandValidator : AbstractValidator<SetAcademicStandingCommand>
{
    public SetAcademicStandingCommandValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.Reason)
            .MaximumLength(500);
    }
}

public class ReviewGradeChangeRequestCommandValidator : AbstractValidator<ReviewGradeChangeRequestCommand>
{
    public ReviewGradeChangeRequestCommandValidator()
    {
        RuleFor(x => x.RequestId)
            .NotEmpty().WithMessage("Grade change request ID is required.");

        RuleFor(x => x.ReviewerUserId)
            .NotEmpty().WithMessage("Reviewer User ID is required.");

        When(x => !x.Approved, () =>
        {
            RuleFor(x => x.ReviewerNotes)
                .NotEmpty().WithMessage("Reviewer notes are required when rejecting a grade change request.")
                .MinimumLength(5).WithMessage("Rejection reason must be at least 5 characters.")
                .MaximumLength(500);
        });
    }
}

public class PublishSemesterGradesCommandValidator : AbstractValidator<PublishSemesterGradesCommand>
{
    public PublishSemesterGradesCommandValidator()
    {
        RuleFor(x => x.SemesterId)
            .NotEmpty().WithMessage("Semester ID is required.");
    }
}
