using SMS.Application.Common.Institution;
using MediatR;
using SMS.Application.Features.StudentPortal.DTOs;

namespace SMS.Application.Features.StudentPortal.Commands;

[RequiresFeature(InstitutionFeature.CourseRegistration)]
public record RegisterCoursesCommand(
    Guid StudentId,
    List<Guid> CourseSectionIds) : IRequest<RegistrationResultDto>;

[RequiresFeature(InstitutionFeature.CourseRegistration)]
public record DropCourseCommand(
    Guid StudentId,
    Guid EnrollmentId,
    string? Reason) : IRequest<RegistrationResultDto>;

public record SubmitAssignmentCommand(
    Guid StudentId,
    Guid AssignmentId,
    string FileUrl,
    string FileName,
    long FileSizeBytes) : IRequest<AssignmentSubmissionDto>;

public record StartExamSittingCommand(
    Guid StudentId,
    Guid ExamId) : IRequest<ExamSittingDto>;

public record SubmitExamAnswerCommand(
    Guid StudentId,
    Guid ExamSittingId,
    Guid QuestionId,
    string? AnswerText,
    Guid? SelectedOptionId) : IRequest<bool>;

public record FinishExamSittingCommand(
    Guid StudentId,
    Guid ExamSittingId) : IRequest<decimal>;

public record UploadDepositSlipCommand(
    Guid StudentId,
    Guid SemesterId,
    decimal Amount,
    string Currency,
    string BankReferenceNumber,
    string DepositSlipUrl) : IRequest<Guid>;
