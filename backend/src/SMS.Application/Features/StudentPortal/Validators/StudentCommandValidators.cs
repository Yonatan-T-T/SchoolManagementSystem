using FluentValidation;
using SMS.Application.Features.StudentPortal.Commands;

namespace SMS.Application.Features.StudentPortal.Validators;

public class RegisterCoursesCommandValidator : AbstractValidator<RegisterCoursesCommand>
{
    public RegisterCoursesCommandValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.CourseSectionIds)
            .NotEmpty().WithMessage("At least one course section must be selected for registration.")
            .Must(list => list != null && list.Count <= 8)
            .WithMessage("Cannot register for more than 8 course sections simultaneously in a single request.");
    }
}

public class DropCourseCommandValidator : AbstractValidator<DropCourseCommand>
{
    public DropCourseCommandValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.EnrollmentId)
            .NotEmpty().WithMessage("Enrollment ID is required.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("A reason for dropping or withdrawing from the course is required.")
            .MinimumLength(5).WithMessage("Drop reason must be at least 5 characters.")
            .MaximumLength(256);
    }
}

public class SubmitAssignmentCommandValidator : AbstractValidator<SubmitAssignmentCommand>
{
    public SubmitAssignmentCommandValidator()
    {
        RuleFor(x => x.AssignmentId)
            .NotEmpty().WithMessage("Assignment ID is required.");

        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("File name is required.")
            .MaximumLength(150);

        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0).WithMessage("File cannot be empty.")
            .LessThanOrEqualTo(25 * 1024 * 1024).WithMessage("File size cannot exceed 25 MB.");

        RuleFor(x => x.FileUrl)
            .NotEmpty().WithMessage("File URL is required.");
    }
}

public class StartExamSittingCommandValidator : AbstractValidator<StartExamSittingCommand>
{
    public StartExamSittingCommandValidator()
    {
        RuleFor(x => x.ExamId)
            .NotEmpty().WithMessage("Exam ID is required.");

        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");
    }
}

public class SubmitExamAnswerCommandValidator : AbstractValidator<SubmitExamAnswerCommand>
{
    public SubmitExamAnswerCommandValidator()
    {
        RuleFor(x => x.ExamSittingId)
            .NotEmpty().WithMessage("Exam sitting ID is required.");

        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.QuestionId)
            .NotEmpty().WithMessage("Question ID is required.");

        RuleFor(x => x)
            .Must(x => x.SelectedOptionId.HasValue || !string.IsNullOrWhiteSpace(x.AnswerText))
            .WithMessage("Either an option choice or written text response must be provided.");
    }
}

public class FinishExamSittingCommandValidator : AbstractValidator<FinishExamSittingCommand>
{
    public FinishExamSittingCommandValidator()
    {
        RuleFor(x => x.ExamSittingId)
            .NotEmpty().WithMessage("Exam sitting ID is required.");

        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");
    }
}

public class UploadDepositSlipCommandValidator : AbstractValidator<UploadDepositSlipCommand>
{
    public UploadDepositSlipCommandValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Deposit amount must be greater than zero.")
            .LessThanOrEqualTo(100000).WithMessage("Deposit amount exceeds single-transaction limit of $100,000.");

        RuleFor(x => x.BankReferenceNumber)
            .NotEmpty().WithMessage("Bank transfer or deposit slip reference number is required.")
            .MaximumLength(100);

        RuleFor(x => x.DepositSlipUrl)
            .NotEmpty().WithMessage("Deposit slip image/document URL is required.");
    }
}
