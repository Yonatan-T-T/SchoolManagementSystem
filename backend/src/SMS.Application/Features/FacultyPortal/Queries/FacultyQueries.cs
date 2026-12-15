using MediatR;
using SMS.Application.Features.FacultyPortal.DTOs;

namespace SMS.Application.Features.FacultyPortal.Queries;

public record GetFacultyDashboardQuery(Guid FacultyUserId) : IRequest<FacultyDashboardDto>;

public record GetAssignedSectionsQuery(Guid FacultyUserId) : IRequest<List<AssignedSectionDto>>;

public record GetSectionGradebookQuery(Guid FacultyUserId, Guid CourseSectionId) : IRequest<SectionGradebookDto>;

public record GetSectionMaterialsQuery(Guid FacultyUserId, Guid CourseSectionId) : IRequest<List<SectionMaterialDto>>;

public record GetAssignmentSubmissionsQuery(Guid FacultyUserId, Guid AssignmentId) : IRequest<List<AssignmentSubmissionDetailDto>>;

public record GetFacultyLeaveHistoryQuery(Guid FacultyUserId) : IRequest<List<FacultyLeaveRequestDto>>;
