using FluentValidation;
using SMS.Application.Features.ManagementPortal.Commands;

namespace SMS.Application.Features.ManagementPortal.Validators;

public class ApproveFacultyLeaveByChairCommandValidator : AbstractValidator<ApproveFacultyLeaveByChairCommand>
{
    public ApproveFacultyLeaveByChairCommandValidator()
    {
        RuleFor(x => x.LeaveRequestId)
            .NotEmpty().WithMessage("Leave request ID is required.");

        RuleFor(x => x.ChairUserId)
            .NotEmpty().WithMessage("Chair User ID is required.");

        When(x => !x.Approved, () =>
        {
            RuleFor(x => x.Notes)
                .NotEmpty().WithMessage("Rejection reason notes are required.")
                .MinimumLength(5).WithMessage("Notes must be at least 5 characters.")
                .MaximumLength(500);
        });
    }
}

public class ApproveFacultyLeaveByDeanCommandValidator : AbstractValidator<ApproveFacultyLeaveByDeanCommand>
{
    public ApproveFacultyLeaveByDeanCommandValidator()
    {
        RuleFor(x => x.LeaveRequestId)
            .NotEmpty().WithMessage("Leave request ID is required.");

        RuleFor(x => x.DeanUserId)
            .NotEmpty().WithMessage("Dean User ID is required.");

        When(x => !x.Approved, () =>
        {
            RuleFor(x => x.Notes)
                .NotEmpty().WithMessage("Rejection reason notes are required.")
                .MinimumLength(5).WithMessage("Notes must be at least 5 characters.")
                .MaximumLength(500);
        });
    }
}

public class AssignInstructorToSectionCommandValidator : AbstractValidator<AssignInstructorToSectionCommand>
{
    public AssignInstructorToSectionCommandValidator()
    {
        RuleFor(x => x.CourseSectionId)
            .NotEmpty().WithMessage("Course section ID is required.");

        RuleFor(x => x.InstructorUserId)
            .NotEmpty().WithMessage("Instructor User ID is required.");
    }
}

public class ApproveCourseOverloadCommandValidator : AbstractValidator<ApproveCourseOverloadCommand>
{
    public ApproveCourseOverloadCommandValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Student ID is required.");

        RuleFor(x => x.ApprovedByUserId)
            .NotEmpty().WithMessage("Approver User ID is required.");

        RuleFor(x => x.SemesterId)
            .NotEmpty().WithMessage("Semester ID is required.");

        RuleFor(x => x.ApprovedMaxCredits)
            .InclusiveBetween(19, 24).WithMessage("Overload requests must specify between 19 and 24 credit hours.");
    }
}
