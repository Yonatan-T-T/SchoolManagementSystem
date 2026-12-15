using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Application.Features.StudentPortal.DTOs;

public record StudentDashboardDto(
    Guid StudentId,
    string StudentIdNumber,
    string FullName,
    string ProgramName,
    string DepartmentName,
    AcademicStanding AcademicStanding,
    decimal CumulativeGpa,
    int TotalCreditsEarned,
    bool HasActiveFinancialHold,
    bool HasActiveAcademicHold,
    string? FinancialHoldReason,
    string? AcademicHoldReason,
    decimal OutstandingBalance,
    List<EnrolledSectionSummaryDto> CurrentEnrollments,
    List<UpcomingDeadlineDto> UpcomingDeadlines,
    List<StudentAnnouncementSummaryDto> Announcements);

public record EnrolledSectionSummaryDto(
    Guid EnrollmentId,
    Guid CourseSectionId,
    string CourseCode,
    string CourseTitle,
    int Credits,
    string SectionNumber,
    string InstructorName,
    ScheduleDays ScheduleDays,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string RoomNumber,
    EnrollmentStatus Status);

public record UpcomingDeadlineDto(
    Guid ItemId,
    string Title,
    string CourseCode,
    string Type, // "Assignment" or "Exam"
    DateTime DueDateUtc,
    bool IsSubmitted);

public record StudentAnnouncementSummaryDto(
    Guid Id,
    string Title,
    string Content,
    string CourseCode,
    string AuthorName,
    DateTime PublishedAtUtc);

public record CourseRegistrationPreviewDto(
    Guid CourseSectionId,
    string CourseCode,
    string CourseTitle,
    string SectionNumber,
    int Credits,
    string InstructorName,
    ScheduleDays ScheduleDays,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string RoomNumber,
    int AvailableSeats,
    bool IsEligible,
    string? IneligibilityReason);

public record RegistrationResultDto(
    bool Success,
    string Message,
    List<Guid> EnrolledSectionIds,
    int TotalCreditsRegistered,
    decimal EstimatedTuitionImpact);

public record ExamSittingDto(
    Guid SittingId,
    Guid ExamId,
    string ExamTitle,
    string CourseCode,
    int DurationMinutes,
    DateTime StartedAtUtc,
    DateTime ServerDeadlineUtc,
    int RemainingSeconds,
    List<ExamQuestionDto> Questions);

public record ExamQuestionDto(
    Guid QuestionId,
    int QuestionNumber,
    string Prompt,
    QuestionType Type,
    decimal Points,
    List<ExamQuestionOptionDto> Options,
    string? CurrentStudentResponse);

public record ExamQuestionOptionDto(
    Guid OptionId,
    string OptionTextHtml,
    int DisplayOrder);

public record AssignmentSubmissionDto(
    Guid SubmissionId,
    Guid AssignmentId,
    string AssignmentTitle,
    string CourseCode,
    DateTime SubmittedAtUtc,
    string FileUrl,
    string OriginalFileName,
    decimal? Score,
    string? FeedbackHtml,
    string Status);

public record StudentGradeReportDto(
    Guid StudentId,
    string StudentIdNumber,
    string FullName,
    decimal CumulativeGpa,
    int TotalCreditsEarned,
    List<SemesterGradeRecordDto> Semesters);

public record SemesterGradeRecordDto(
    Guid SemesterId,
    string SemesterName,
    decimal SemesterGpa,
    int SemesterCreditsAttempted,
    int SemesterCreditsEarned,
    List<CourseGradeItemDto> Courses);

public record CourseGradeItemDto(
    string CourseCode,
    string CourseTitle,
    int Credits,
    decimal ContinuousAssessmentScore,
    decimal ExamScore,
    decimal FinalScore,
    string LetterGrade,
    decimal GradePoints,
    bool IsPassed);

public record VerifiableTranscriptDto(
    Guid StudentId,
    string StudentIdNumber,
    string FullName,
    string DegreeTitle,
    DateTime IssuedAtUtc,
    string VerificationCode,
    string CryptographicSignature,
    decimal CumulativeGpa,
    int TotalCreditsEarned,
    AcademicStanding Standing,
    List<SemesterGradeRecordDto> Semesters);

/// <summary>One exam the student can see (published, for a section they are enrolled in) and where they stand with it.</summary>
public record StudentExamListItemDto(
    Guid ExamId,
    Guid CourseSectionId,
    string CourseCode,
    string CourseTitle,
    string Title,
    DateTime StartWindowUtc,
    DateTime EndWindowUtc,
    int DurationMinutes,
    decimal TotalMarks,
    string Status, // Upcoming | Open | InProgress | Submitted | Closed
    Guid? SittingId,
    decimal? Score);

public record StudentAssignmentDto(
    Guid AssignmentId,
    Guid CourseSectionId,
    string CourseCode,
    string CourseTitle,
    string Title,
    string InstructionsHtml,
    decimal MaxScore,
    DateTime DueDateUtc,
    bool AllowLateSubmission,
    string? SubmissionStatus,
    DateTime? SubmittedAtUtc,
    decimal? Score,
    string? FeedbackHtml);
