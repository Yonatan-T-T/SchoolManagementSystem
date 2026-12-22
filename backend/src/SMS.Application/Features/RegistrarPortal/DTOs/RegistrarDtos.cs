using SMS.Domain.Enums;

namespace SMS.Application.Features.RegistrarPortal.DTOs;

public record StudentSummaryDto(
    Guid StudentId,
    Guid UserId,
    string StudentIdNumber,
    string FullName,
    string? Email,
    string ProgramName,
    string DepartmentName,
    AcademicStanding AcademicStanding,
    decimal CumulativeGpa,
    int TotalCreditsEarned,
    bool HasActiveFinancialHold,
    bool HasActiveAcademicHold,
    DateOnly AdmissionDate);

public record CourseDetailDto(
    Guid CourseId,
    string Code,
    string Title,
    string Description,
    int Credits,
    int LectureHours,
    int LabHours,
    bool HasLabFee,
    string DepartmentName,
    List<CoursePrerequisiteDetailDto> Prerequisites);

public record CoursePrerequisiteDetailDto(
    Guid PrerequisiteCourseId,
    string PrerequisiteCode,
    string PrerequisiteTitle,
    PrerequisiteType Type,
    string MinimumGrade);

public record SemesterDetailDto(
    Guid SemesterId,
    string Name,
    SemesterTerm Term,
    DateOnly StartDate,
    DateOnly EndDate,
    DateTime RegistrationStartDateUtc,
    DateTime RegistrationEndDateUtc,
    DateTime AddDropDeadlineUtc,
    DateTime GradeSubmissionDeadlineUtc,
    bool IsCurrent);

public record PendingGradeChangeDto(
    Guid RequestId,
    Guid GradeRecordId,
    string StudentIdNumber,
    string StudentName,
    string CourseCode,
    string SectionNumber,
    string InstructorName,
    decimal OldScore,
    decimal NewScore,
    string OldGrade,
    string NewGrade,
    string Justification,
    DateTime RequestedAtUtc);

public record EnrollmentVerificationLetterDto(
    string ReferenceNumber,
    DateTime IssuedAtUtc,
    string StudentIdNumber,
    string StudentFullName,
    string ProgramName,
    DegreeType DegreeType,
    string CurrentSemesterName,
    AcademicStanding Standing,
    decimal CumulativeGpa,
    int TotalCreditsEarned,
    string VerificationUrl,
    string SecurityStampHash);
