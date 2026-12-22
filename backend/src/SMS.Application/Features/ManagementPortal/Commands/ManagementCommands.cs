using SMS.Application.Common.Institution;
using MediatR;

namespace SMS.Application.Features.ManagementPortal.Commands;

public record ApproveFacultyLeaveByChairCommand(
    Guid LeaveRequestId,
    Guid ChairUserId,
    bool Approved,
    string? Notes = null) : IRequest<bool>;

public record ApproveFacultyLeaveByDeanCommand(
    Guid LeaveRequestId,
    Guid DeanUserId,
    bool Approved,
    string? Notes = null) : IRequest<bool>;

public record AssignInstructorToSectionCommand(
    Guid CourseSectionId,
    Guid InstructorUserId,
    Guid AssignedByUserId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.CreditOverload)]
public record ApproveCourseOverloadCommand(
    Guid StudentId,
    Guid SemesterId,
    Guid ApprovedByUserId,
    int ApprovedMaxCredits = 21,
    string? Justification = null) : IRequest<bool>;
