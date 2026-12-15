using MediatR;
using SMS.Domain.Entities.Students;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.ManagementPortal.Commands;
using SMS.Domain.Enums;

namespace SMS.Application.Features.ManagementPortal.Handlers;

public class ManagementCommandHandlers :
    IRequestHandler<ApproveFacultyLeaveByChairCommand, bool>,
    IRequestHandler<ApproveFacultyLeaveByDeanCommand, bool>,
    IRequestHandler<AssignInstructorToSectionCommand, bool>,
    IRequestHandler<ApproveCourseOverloadCommand, bool>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ICurrentUserService? _currentUserService;

    public ManagementCommandHandlers(ISMSDbContext dbContext, ICurrentUserService? currentUserService = null)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(ApproveFacultyLeaveByChairCommand request, CancellationToken cancellationToken)
    {
        var leave = await _dbContext.FacultyLeaveRequests
            .FirstOrDefaultAsync(l => l.Id == request.LeaveRequestId, cancellationToken);

        if (leave == null)
            throw new KeyNotFoundException("Faculty leave request not found.");

        if (_currentUserService != null && _currentUserService.IsAuthenticated && _currentUserService.IsInRole("DepartmentHead"))
        {
            if (_currentUserService.DepartmentId.HasValue && leave.DepartmentId != _currentUserService.DepartmentId.Value)
            {
                throw new ForbiddenAccessException("Forbidden: Department Chairs can only review leave requests originating from their own department.");
            }
        }

        if (leave.Status != ApprovalStatus.Pending)
            throw new InvalidOperationException($"Leave request is already finalized with status: {leave.Status}.");

        if (request.Approved)
        {
            leave.ChairApprove(request.ChairUserId, request.Notes);
        }
        else
        {
            leave.ChairReject(request.ChairUserId, request.Notes ?? "Rejected by Department Head.");
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> Handle(ApproveFacultyLeaveByDeanCommand request, CancellationToken cancellationToken)
    {
        var leave = await _dbContext.FacultyLeaveRequests
            .FirstOrDefaultAsync(l => l.Id == request.LeaveRequestId, cancellationToken);

        if (leave == null)
            throw new KeyNotFoundException("Faculty leave request not found.");

        if (leave.Status != ApprovalStatus.Pending)
            throw new InvalidOperationException($"Leave request is already finalized with status: {leave.Status}.");

        if (leave.ChairReviewedAtUtc == null)
            throw new InvalidOperationException("First-tier review pending: Department Chair must review before Dean approval.");

        if (request.Approved)
        {
            leave.DeanApprove(request.DeanUserId, request.Notes);
        }
        else
        {
            leave.DeanReject(request.DeanUserId, request.Notes ?? "Rejected by Academic Dean.");
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> Handle(AssignInstructorToSectionCommand request, CancellationToken cancellationToken)
    {
        var section = await _dbContext.CourseSections
            .Include(cs => cs.Course)
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        var instructorProfile = await _dbContext.FacultyProfiles
            .FirstOrDefaultAsync(fp => fp.UserId == request.InstructorUserId, cancellationToken);

        if (instructorProfile == null)
            throw new KeyNotFoundException("Faculty profile not found for assigned instructor.");

        // WORKLOAD VALIDATION: Calculate current semester teaching load
        var currentAssignedSections = await _dbContext.CourseSections
            .Include(cs => cs.Course)
            .Where(cs => cs.SemesterId == section.SemesterId && cs.InstructorId == request.InstructorUserId && cs.Id != section.Id)
            .ToListAsync(cancellationToken);

        var clash = currentAssignedSections.FirstOrDefault(cs => cs.HasTimeConflictWith(section.ScheduleDays, section.StartTime, section.EndTime));
        if (clash != null)
            throw new InvalidOperationException($"Schedule Conflict: this instructor already teaches {clash.Course.Code}-{clash.SectionNumber} at an overlapping time.");

        int currentTeachingCredits = currentAssignedSections.Sum(cs => cs.Course.Credits);
        int proposedTotal = currentTeachingCredits + section.Course.Credits;

        if (proposedTotal > instructorProfile.MaxTeachingLoadCredits)
        {
            throw new InvalidOperationException($"Workload Exceeded: Faculty member max teaching load is {instructorProfile.MaxTeachingLoadCredits} credits. Current: {currentTeachingCredits} credits. Attempted total: {proposedTotal} credits.");
        }

        // Schedule clash check for the instructor
        foreach (var cs in currentAssignedSections)
        {
            if (cs.HasTimeConflictWith(section.ScheduleDays, section.StartTime, section.EndTime))
            {
                throw new InvalidOperationException($"Instructor Schedule Conflict: Already teaching {cs.Course.Code}-{cs.SectionNumber} during this time.");
            }
        }

        section.AssignInstructor(request.InstructorUserId);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> Handle(ApproveCourseOverloadCommand request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException("Student not found.");

        // Verify minimum GPA for overload (must be at least 3.00)
        if (student.CumulativeGpa < 3.00m)
        {
            throw new InvalidOperationException($"Overload Denied: Minimum cumulative GPA of 3.00 required for credit overload. Current GPA: {student.CumulativeGpa}.");
        }

        var semesterExists = await _dbContext.Semesters.AnyAsync(sem => sem.Id == request.SemesterId, cancellationToken);
        if (!semesterExists)
            throw new KeyNotFoundException("Semester not found.");

        var existing = await _dbContext.CreditOverloadApprovals
            .FirstOrDefaultAsync(a => a.StudentId == student.Id && a.SemesterId == request.SemesterId, cancellationToken);

        if (existing == null)
        {
            _dbContext.CreditOverloadApprovals.Add(new CreditOverloadApproval(
                student.Id, request.SemesterId, request.ApprovedMaxCredits, request.ApprovedByUserId, request.Justification));
        }
        else
        {
            existing.Update(request.ApprovedMaxCredits, request.ApprovedByUserId, request.Justification);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
