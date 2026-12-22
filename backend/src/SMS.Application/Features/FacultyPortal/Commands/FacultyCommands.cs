using SMS.Application.Common.Institution;
using MediatR;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FacultyPortal.Commands;

public record UploadCourseMaterialCommand(
    Guid FacultyUserId,
    Guid CourseSectionId,
    string Title,
    string Description,
    int DisplayOrder,
    string OriginalFileName,
    string StorageUrl,
    long FileSizeBytes,
    string ContentType) : IRequest<Guid>;

public record CreateCourseAnnouncementCommand(
    Guid FacultyUserId,
    Guid CourseSectionId,
    string Title,
    string ContentHtml,
    bool IsPinned = false) : IRequest<Guid>;

public record CreateAssignmentCommand(
    Guid FacultyUserId,
    Guid CourseSectionId,
    string Title,
    string InstructionsHtml,
    decimal MaxScore,
    decimal WeightPercentage,
    DateTime DueDateUtc,
    bool AllowLateSubmission) : IRequest<Guid>;

public record GradeAssignmentSubmissionCommand(
    Guid FacultyUserId,
    Guid SubmissionId,
    decimal Score,
    string? FeedbackHtml) : IRequest<bool>;

public record CreateExamQuestionDto(
    int QuestionNumber,
    string QuestionTextHtml,
    QuestionType QuestionType,
    decimal Points,
    List<CreateExamQuestionOptionDto> Options);

public record CreateExamQuestionOptionDto(
    string OptionTextHtml,
    bool IsCorrect,
    int DisplayOrder);

public record CreateExamCommand(
    Guid FacultyUserId,
    Guid CourseSectionId,
    string Title,
    string DescriptionHtml,
    int DurationMinutes,
    DateTime StartWindowUtc,
    DateTime EndWindowUtc,
    decimal TotalMarks,
    decimal PassMarks,
    bool RandomizeQuestions,
    List<CreateExamQuestionDto> Questions) : IRequest<Guid>;

public record PublishExamCommand(
    Guid FacultyUserId,
    Guid ExamId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.LetterGrades)]
public record UpdateStudentGradeCommand(
    Guid FacultyUserId,
    Guid GradeRecordId,
    decimal ContinuousScore,
    decimal ExamScore) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.LetterGrades)]
public record SubmitSectionGradesCommand(
    Guid FacultyUserId,
    Guid CourseSectionId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.LetterGrades)]
public record RequestGradeChangeCommand(
    Guid FacultyUserId,
    Guid GradeRecordId,
    decimal ProposedContinuousScore,
    decimal ProposedExamScore,
    string Justification) : IRequest<Guid>;

public record SubmitFacultyLeaveRequestCommand(
    Guid FacultyUserId,
    Guid DepartmentId,
    LeaveType LeaveType,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason,
    Guid? SubstituteFacultyUserId = null) : IRequest<Guid>;
