using MediatR;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Domain.Enums;

namespace SMS.Application.Features.RegistrarPortal.Queries;

public record GetAllStudentsQuery(
    string? SearchTerm = null,
    Guid? ProgramId = null,
    AcademicStanding? Standing = null,
    int? Skip = null,
    int? Take = null) : IRequest<List<StudentSummaryDto>>;

public record CountStudentsQuery(
    string? SearchTerm = null,
    Guid? ProgramId = null,
    AcademicStanding? Standing = null) : IRequest<int>;

public record GetStudentByIdQuery(Guid StudentId) : IRequest<StudentSummaryDto>;

public record GetAllCoursesQuery(Guid? DepartmentId = null) : IRequest<List<CourseDetailDto>>;

public record GetActiveSemestersQuery() : IRequest<List<SemesterDetailDto>>;

public record GetPendingGradeChangeRequestsQuery(SMS.Application.Common.PageRequest? Page = null) : IRequest<SMS.Application.Common.Paged<PendingGradeChangeDto>>;

public record IssueEnrollmentVerificationLetterQuery(Guid StudentId) : IRequest<EnrollmentVerificationLetterDto>;
