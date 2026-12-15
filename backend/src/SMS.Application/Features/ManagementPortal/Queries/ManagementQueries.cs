using MediatR;
using SMS.Application.Features.ManagementPortal.DTOs;

namespace SMS.Application.Features.ManagementPortal.Queries;

public record GetExecutiveDashboardQuery() : IRequest<ExecutiveDashboardDto>;

public record GetFacultyWorkloadSummaryQuery(Guid? DepartmentId = null) : IRequest<List<FacultyWorkloadDto>>;

public record GetPendingLeaveApprovalsQuery(Guid ReviewerUserId, bool IsDean = false, SMS.Application.Common.PageRequest? Page = null) : IRequest<SMS.Application.Common.Paged<PendingApprovalSummaryDto>>;
