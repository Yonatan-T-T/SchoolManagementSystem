using MediatR;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Domain.Enums;

namespace SMS.Application.Features.RegistrarPortal.Commands;

public record AdmitStudentCommand(
    string FirstName,
    string LastName,
    string Email,
    string InitialPassword,
    string? PhoneNumber,
    string? NationalId,
    Guid ProgramId,
    DateOnly AdmissionDate,
    Guid? CurrentSemesterId = null) : IRequest<StudentSummaryDto>;

public record SetAcademicStandingCommand(
    Guid StudentId,
    AcademicStanding Standing,
    string Reason) : IRequest<bool>;

public record ApplyAcademicHoldCommand(
    Guid StudentId,
    string Reason,
    Guid PlacedByUserId) : IRequest<Guid>;

public record ReleaseAcademicHoldCommand(
    Guid HoldId,
    Guid ResolvedByUserId) : IRequest<bool>;

public record ConfigureAcademicCalendarCommand(
    string AcademicYearName,
    DateOnly YearStartDate,
    DateOnly YearEndDate,
    string SemesterName,
    SemesterTerm Term,
    DateOnly SemesterStartDate,
    DateOnly SemesterEndDate,
    DateTime RegistrationStartDateUtc,
    DateTime RegistrationEndDateUtc,
    DateTime AddDropDeadlineUtc,
    DateTime GradeSubmissionDeadlineUtc) : IRequest<Guid>;

public record CreateCourseCommand(
    Guid DepartmentId,
    string Code,
    string Title,
    string Description,
    int Credits,
    int LectureHours,
    int LabHours,
    bool HasLabFee) : IRequest<Guid>;

public record ConfigureCoursePrerequisiteCommand(
    Guid CourseId,
    Guid PrerequisiteCourseId,
    PrerequisiteType Type,
    string MinimumGrade) : IRequest<bool>;

public record CreateCourseSectionCommand(
    Guid CourseId,
    Guid SemesterId,
    string SectionNumber,
    string RoomNumber,
    ScheduleDays ScheduleDays,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int MaxCapacity,
    Guid? InstructorId = null) : IRequest<Guid>;

public record ReviewGradeChangeRequestCommand(
    Guid RequestId,
    Guid ReviewerUserId,
    bool Approved,
    string? ReviewerNotes) : IRequest<bool>;

public record PublishSemesterGradesCommand(
    Guid SemesterId,
    Guid PublishedByUserId) : IRequest<int>;
