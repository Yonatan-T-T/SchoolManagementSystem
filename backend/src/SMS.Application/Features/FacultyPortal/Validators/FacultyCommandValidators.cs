using FluentValidation;
using SMS.Application.Features.FacultyPortal.Commands;

namespace SMS.Application.Features.FacultyPortal.Validators;

public class UploadCourseMaterialCommandValidator : AbstractValidator<UploadCourseMaterialCommand>
{
    public UploadCourseMaterialCommandValidator()
    {
        RuleFor(x => x.CourseSectionId)
            .NotEmpty().WithMessage("Course section ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Material module title is required.")
            .Length(3, 150).WithMessage("Title must be between 3 and 150 characters.");

        RuleFor(x => x.OriginalFileName)
            .NotEmpty().WithMessage("File name is required.")
            .MaximumLength(150);

        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0).WithMessage("Uploaded file cannot be empty.")
            .LessThanOrEqualTo(25 * 1024 * 1024).WithMessage("File size cannot exceed 25 MB.");

        RuleFor(x => x.StorageUrl)
            .NotEmpty().WithMessage("File storage URL is required.");
    }
}

public class CreateCourseAnnouncementCommandValidator : AbstractValidator<CreateCourseAnnouncementCommand>
{
    public CreateCourseAnnouncementCommandValidator()
    {
        RuleFor(x => x.CourseSectionId)
            .NotEmpty().WithMessage("Course section ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Announcement title is required.")
            .Length(3, 150).WithMessage("Title must be between 3 and 150 characters.");

        RuleFor(x => x.ContentHtml)
            .NotEmpty().WithMessage("Announcement content is required.");
    }
}

public class CreateAssignmentCommandValidator : AbstractValidator<CreateAssignmentCommand>
{
    public CreateAssignmentCommandValidator()
    {
        RuleFor(x => x.CourseSectionId)
            .NotEmpty().WithMessage("Course section ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Assignment title is required.")
            .Length(3, 150).WithMessage("Title must be between 3 and 150 characters.");

        RuleFor(x => x.InstructionsHtml)
            .NotEmpty().WithMessage("Assignment instructions are required.");

        RuleFor(x => x.MaxScore)
            .InclusiveBetween(1, 100).WithMessage("Maximum score must be between 1 and 100 points.");

        RuleFor(x => x.WeightPercentage)
            .InclusiveBetween(1, 100).WithMessage("Weight percentage must be between 1% and 100%.");

        RuleFor(x => x.DueDateUtc)
            .NotEmpty().WithMessage("Assignment due date is required.")
            .GreaterThan(DateTime.UtcNow).WithMessage("Due date must be in the future.");
    }
}

public class GradeAssignmentSubmissionCommandValidator : AbstractValidator<GradeAssignmentSubmissionCommand>
{
    public GradeAssignmentSubmissionCommandValidator()
    {
        RuleFor(x => x.SubmissionId)
            .NotEmpty().WithMessage("Submission ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.Score)
            .InclusiveBetween(0, 100).WithMessage("Score must be between 0 and 100 points.");
    }
}

public class CreateExamCommandValidator : AbstractValidator<CreateExamCommand>
{
    public CreateExamCommandValidator()
    {
        RuleFor(x => x.CourseSectionId)
            .NotEmpty().WithMessage("Course section ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Exam title is required.")
            .Length(3, 150).WithMessage("Exam title must be between 3 and 150 characters.");

        RuleFor(x => x.DurationMinutes)
            .InclusiveBetween(5, 360).WithMessage("Exam duration must be between 5 and 360 minutes.");

        RuleFor(x => x.StartWindowUtc)
            .NotEmpty().WithMessage("Start window is required.");

        RuleFor(x => x.EndWindowUtc)
            .NotEmpty().WithMessage("End window is required.")
            .GreaterThan(x => x.StartWindowUtc).WithMessage("End window must be after start window.");

        RuleFor(x => x.TotalMarks)
            .GreaterThan(0).WithMessage("Total marks must be greater than zero.");

        RuleFor(x => x.PassMarks)
            .GreaterThanOrEqualTo(0).WithMessage("Pass marks cannot be negative.")
            .LessThanOrEqualTo(x => x.TotalMarks).WithMessage("Pass marks cannot exceed total marks.");

        RuleFor(x => x.Questions)
            .NotEmpty().WithMessage("Exam must contain at least one question.");
    }
}

public class PublishExamCommandValidator : AbstractValidator<PublishExamCommand>
{
    public PublishExamCommandValidator()
    {
        RuleFor(x => x.ExamId)
            .NotEmpty().WithMessage("Exam ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");
    }
}

public class UpdateStudentGradeCommandValidator : AbstractValidator<UpdateStudentGradeCommand>
{
    public UpdateStudentGradeCommandValidator()
    {
        RuleFor(x => x.GradeRecordId)
            .NotEmpty().WithMessage("Grade record ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.ContinuousScore)
            .InclusiveBetween(0, 100).WithMessage("Continuous assessment score must be between 0 and 100.");

        RuleFor(x => x.ExamScore)
            .InclusiveBetween(0, 100).WithMessage("Exam score must be between 0 and 100.");
    }
}

public class SubmitSectionGradesCommandValidator : AbstractValidator<SubmitSectionGradesCommand>
{
    public SubmitSectionGradesCommandValidator()
    {
        RuleFor(x => x.CourseSectionId)
            .NotEmpty().WithMessage("Course section ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");
    }
}

public class RequestGradeChangeCommandValidator : AbstractValidator<RequestGradeChangeCommand>
{
    public RequestGradeChangeCommandValidator()
    {
        RuleFor(x => x.GradeRecordId)
            .NotEmpty().WithMessage("Grade record ID is required.");

        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        RuleFor(x => x.ProposedContinuousScore)
            .InclusiveBetween(0, 100).WithMessage("Proposed continuous score must be between 0 and 100.");

        RuleFor(x => x.ProposedExamScore)
            .InclusiveBetween(0, 100).WithMessage("Proposed exam score must be between 0 and 100.");

        RuleFor(x => x.Justification)
            .NotEmpty().WithMessage("Justification for grade change is required.")
            .MinimumLength(10).WithMessage("Justification must be at least 10 characters explaining the grading discrepancy.")
            .MaximumLength(500);
    }
}

public class SubmitFacultyLeaveRequestCommandValidator : AbstractValidator<SubmitFacultyLeaveRequestCommand>
{
    public SubmitFacultyLeaveRequestCommandValidator()
    {
        RuleFor(x => x.FacultyUserId)
            .NotEmpty().WithMessage("Faculty User ID is required.");

        // DepartmentId is ignored: the handler routes leave to the instructor's own department.

        RuleFor(x => x.StartDate)
            .NotEmpty().WithMessage("Leave start date is required.");

        RuleFor(x => x.EndDate)
            .NotEmpty().WithMessage("Leave end date is required.")
            .GreaterThanOrEqualTo(x => x.StartDate).WithMessage("End date must be on or after start date.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Reason for leave request is required.")
            .MinimumLength(10).WithMessage("Reason must be at least 10 characters.")
            .MaximumLength(500);
    }
}
