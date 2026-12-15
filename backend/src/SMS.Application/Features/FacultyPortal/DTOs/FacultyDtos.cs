using SMS.Domain.Enums;

namespace SMS.Application.Features.FacultyPortal.DTOs;

public record FacultyDashboardDto(
    Guid FacultyUserId,
    string FullName,
    string Title,
    string DepartmentName,
    string OfficeLocation,
    int AssignedSectionsCount,
    int TotalStudentsCount,
    int PendingAssignmentsToGradeCount,
    List<AssignedSectionDto> AssignedSections);

public record AssignedSectionDto(
    Guid CourseSectionId,
    string CourseCode,
    string CourseTitle,
    int Credits,
    string SectionNumber,
    string RoomNumber,
    ScheduleDays ScheduleDays,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int EnrolledStudentsCount,
    int MaxCapacity);

public record SectionGradebookDto(
    Guid CourseSectionId,
    string CourseCode,
    string SectionNumber,
    bool IsGradesLocked,
    DateTime? SubmittedToRegistrarAtUtc,
    List<StudentGradeEntryDto> Students);

public record StudentGradeEntryDto(
    Guid GradeRecordId,
    Guid StudentId,
    string StudentIdNumber,
    string StudentName,
    decimal ContinuousAssessmentScore,
    decimal ExamScore,
    decimal FinalScore,
    string FinalLetterGrade,
    decimal GradePoints,
    bool IsLocked);

public record FacultyLeaveRequestDto(
    Guid Id,
    LeaveType LeaveType,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason,
    string? SubstituteName,
    ApprovalStatus Status,
    string? ChairNotes,
    string? DeanNotes,
    DateTime CreatedAtUtc);

public record SectionMaterialDto(
    Guid ModuleId,
    string Title,
    string Description,
    int DisplayOrder,
    List<MaterialAttachmentDto> Attachments);

public record MaterialAttachmentDto(
    Guid AttachmentId,
    string OriginalFileName,
    string StorageUrl,
    long FileSizeBytes,
    string ContentType);

public record AssignmentSubmissionDetailDto(
    Guid SubmissionId,
    Guid AssignmentId,
    Guid StudentId,
    string StudentIdNumber,
    string StudentName,
    DateTime SubmittedAtUtc,
    string FileUrl,
    string OriginalFileName,
    decimal? Score,
    string? FeedbackHtml,
    AssignmentSubmissionStatus Status);
