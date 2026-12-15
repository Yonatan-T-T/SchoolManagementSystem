using SMS.Domain.Enums;

namespace SMS.Application.Features.ManagementPortal.DTOs;

public record ExecutiveDashboardDto(
    int TotalEnrolledStudents,
    int TotalFacultyMembers,
    int TotalActiveSections,
    decimal TotalRevenueBilled,
    decimal TotalRevenueCollected,
    decimal OverallCollectionRate,
    decimal OverallPassRate,
    List<DepartmentPerformanceDto> DepartmentPerformance,
    List<GradeAnomalyDto> GradeAnomalies,
    List<PendingApprovalSummaryDto> PendingApprovals);

public record DepartmentPerformanceDto(
    Guid DepartmentId,
    string DepartmentCode,
    string DepartmentName,
    int StudentsCount,
    int FacultyCount,
    int SectionsCount,
    decimal AverageGpa,
    decimal PassRatePercentage);

public record GradeAnomalyDto(
    Guid CourseSectionId,
    string CourseCode,
    string SectionNumber,
    string InstructorName,
    int TotalStudents,
    decimal FailureRatePercentage,
    decimal HighGradePercentage, // A/A+ rate
    string AnomalyType, // "HighFailureRate" or "GradeInflation"
    string WarningMessage);

public record PendingApprovalSummaryDto(
    Guid ItemId,
    string Type, // "FacultyLeave", "GradeChange", "OverloadException"
    string RequesterName,
    string Description,
    DateTime SubmittedAtUtc,
    string CurrentStage);

public record FacultyWorkloadDto(
    Guid FacultyUserId,
    string FullName,
    string Title,
    string DepartmentName,
    int MaxTeachingLoadCredits,
    int AssignedTeachingCredits,
    int AssignedSectionsCount,
    bool IsOverloaded,
    List<AssignedCourseSectionBriefDto> Sections);

public record AssignedCourseSectionBriefDto(
    Guid CourseSectionId,
    string CourseCode,
    string CourseTitle,
    string SectionNumber,
    int Credits,
    int EnrolledStudentsCount);
