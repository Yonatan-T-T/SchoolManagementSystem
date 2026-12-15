using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Security;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Security.Authorization;

public class MustOwnStudentResourceHandler : AuthorizationHandler<MustOwnStudentResourceRequirement, Guid>
{
    private readonly SMSDbContext _dbContext;

    public MustOwnStudentResourceHandler(SMSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MustOwnStudentResourceRequirement requirement,
        Guid targetStudentId)
    {
        // Elevated staff roles bypass IDOR check
        if (context.User.IsInRole("Registrar") ||
            context.User.IsInRole("Secretary") ||
            context.User.IsInRole("Dean") ||
            context.User.IsInRole("AcademicVP") ||
            context.User.IsInRole("FinanceDirector") ||
            context.User.IsInRole("SuperAdmin"))
        {
            context.Succeed(requirement);
            return;
        }

        string? userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var currentUserId))
        {
            return;
        }

        // Verify if targetStudentId belongs to currentUserId
        bool isOwner = await _dbContext.Students
            .AsNoTracking()
            .AnyAsync(s => s.Id == targetStudentId && s.UserId == currentUserId);

        if (isOwner)
        {
            context.Succeed(requirement);
        }
    }
}

public class MustBeAssignedSectionInstructorHandler : AuthorizationHandler<MustBeAssignedSectionInstructorRequirement, Guid>
{
    private readonly SMSDbContext _dbContext;

    public MustBeAssignedSectionInstructorHandler(SMSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MustBeAssignedSectionInstructorRequirement requirement,
        Guid targetCourseSectionId)
    {
        // Elevated academic management bypasses instructor assignment check
        if (context.User.IsInRole("Dean") ||
            context.User.IsInRole("AcademicVP") ||
            context.User.IsInRole("Registrar") ||
            context.User.IsInRole("SuperAdmin"))
        {
            context.Succeed(requirement);
            return;
        }

        string? userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var currentUserId))
        {
            return;
        }

        // Check if current user is the assigned instructor of the section
        var section = await _dbContext.CourseSections
            .AsNoTracking()
            .Include(cs => cs.Course)
            .FirstOrDefaultAsync(cs => cs.Id == targetCourseSectionId);

        if (section == null)
            return;

        if (section.InstructorId == currentUserId)
        {
            context.Succeed(requirement);
            return;
        }

        // If DepartmentHead, check if section belongs to their department
        if (context.User.IsInRole("DepartmentHead"))
        {
            bool isDepartmentHead = await _dbContext.Departments
                .AsNoTracking()
                .AnyAsync(d => d.Id == section.Course.DepartmentId && d.HeadId == currentUserId);

            if (isDepartmentHead)
            {
                context.Succeed(requirement);
            }
        }
    }
}
