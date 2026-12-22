using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.FacultyPortal.DTOs;
using SMS.Application.Features.FacultyPortal.Queries;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FacultyPortal.Handlers;

public class FacultyQueryHandlers :
    IRequestHandler<GetFacultyDashboardQuery, FacultyDashboardDto>,
    IRequestHandler<GetAssignedSectionsQuery, List<AssignedSectionDto>>,
    IRequestHandler<GetSectionGradebookQuery, SectionGradebookDto>,
    IRequestHandler<GetSectionMaterialsQuery, List<SectionMaterialDto>>,
    IRequestHandler<GetAssignmentSubmissionsQuery, List<AssignmentSubmissionDetailDto>>,
    IRequestHandler<GetFacultyLeaveHistoryQuery, List<FacultyLeaveRequestDto>>
{
    private readonly ISMSDbContext _dbContext;
    private readonly IInstitutionSettingsProvider? _institution;

    public FacultyQueryHandlers(ISMSDbContext dbContext, IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _institution = institution;
    }

    /// <summary>
    /// K-12 subject classes exist in both semesters from the start of the year; a teacher works in the current one, so
    /// their lists show it only (otherwise every class appears twice). Null for a university: lists unchanged.
    /// </summary>
    private Task<Guid?> SchoolSemesterAsync(CancellationToken ct) =>
        _institution == null ? Task.FromResult<Guid?>(null) : SMS.Application.Features.Classes.ClassRules.SchoolListingSemesterAsync(_dbContext, _institution, ct);

    public async Task<FacultyDashboardDto> Handle(GetFacultyDashboardQuery request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.FacultyUserId, cancellationToken);
        if (user == null)
            throw new KeyNotFoundException("Faculty user not found.");

        var profile = await _dbContext.FacultyProfiles
            .Include(fp => fp.Department)
            .FirstOrDefaultAsync(fp => fp.UserId == request.FacultyUserId, cancellationToken);

        var schoolSemester = await SchoolSemesterAsync(cancellationToken);
        var sections = await _dbContext.CourseSections
            .AsNoTracking()
            .Include(cs => cs.Course)
            .Where(cs => cs.InstructorId == request.FacultyUserId)
            .Where(cs => schoolSemester == null || cs.SemesterId == schoolSemester)
            .Select(cs => new AssignedSectionDto(
                cs.Id,
                cs.Course.Code,
                cs.Course.Title,
                cs.Course.Credits,
                cs.SectionNumber,
                cs.RoomNumber,
                cs.ScheduleDays,
                cs.StartTime,
                cs.EndTime,
                cs.CurrentEnrollment,
                cs.MaxCapacity))
            .ToListAsync(cancellationToken);

        var sectionIds = sections.Select(s => s.CourseSectionId).ToList();

        int totalStudents = await _dbContext.Enrollments
            .CountAsync(e => sectionIds.Contains(e.CourseSectionId) && e.Status == EnrollmentStatus.Enrolled, cancellationToken);

        int pendingSubmissions = await _dbContext.AssignmentSubmissions
            .CountAsync(sub => sectionIds.Contains(sub.Assignment.CourseSectionId) && sub.Status == AssignmentSubmissionStatus.Submitted, cancellationToken);

        return new FacultyDashboardDto(
            request.FacultyUserId,
            user.FullName,
            profile?.Title ?? "Faculty Member",
            profile?.Department?.Name ?? "Academic Department",
            profile?.OfficeLocation ?? "Faculty Office",
            sections.Count,
            totalStudents,
            pendingSubmissions,
            sections);
    }

    public async Task<List<AssignedSectionDto>> Handle(GetAssignedSectionsQuery request, CancellationToken cancellationToken)
    {
        var schoolSemester = await SchoolSemesterAsync(cancellationToken);
        return await _dbContext.CourseSections
            .AsNoTracking()
            .Include(cs => cs.Course)
            .Where(cs => cs.InstructorId == request.FacultyUserId)
            .Where(cs => schoolSemester == null || cs.SemesterId == schoolSemester)
            .Select(cs => new AssignedSectionDto(
                cs.Id,
                cs.Course.Code,
                cs.Course.Title,
                cs.Course.Credits,
                cs.SectionNumber,
                cs.RoomNumber,
                cs.ScheduleDays,
                cs.StartTime,
                cs.EndTime,
                cs.CurrentEnrollment,
                cs.MaxCapacity))
            .ToListAsync(cancellationToken);
    }

    public async Task<SectionGradebookDto> Handle(GetSectionGradebookQuery request, CancellationToken cancellationToken)
    {
        var section = await _dbContext.CourseSections
            .AsNoTracking()
            .Include(cs => cs.Course)
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        if (section.InstructorId != request.FacultyUserId)
            throw new SMS.Application.Common.Exceptions.ForbiddenAccessException("You are not the assigned instructor for this course section.");

        await SMS.Application.Features.Grades.GradePosting.EnsureRecordsAsync(_dbContext, section.Id, cancellationToken);

        // Students who dropped or withdrew are no longer graded.
        var gradeRecords = await _dbContext.GradeRecords
            .AsNoTracking()
            .Include(gr => gr.Student)
                .ThenInclude(s => s.User)
            .Where(gr => gr.CourseSectionId == request.CourseSectionId
                && gr.Enrollment.Status != SMS.Domain.Enums.EnrollmentStatus.Dropped && gr.Enrollment.Status != SMS.Domain.Enums.EnrollmentStatus.Withdrawn)
            .OrderBy(gr => gr.Student.User.LastName).ThenBy(gr => gr.Student.User.FirstName)
            .ToListAsync(cancellationToken);

        bool isLocked = gradeRecords.Any(gr => gr.IsLocked);
        DateTime? submittedAt = gradeRecords.FirstOrDefault(gr => gr.SubmittedToRegistrarAtUtc != null)?.SubmittedToRegistrarAtUtc;

        var studentEntries = gradeRecords.Select(gr => new StudentGradeEntryDto(
            gr.Id,
            gr.StudentId,
            gr.Student.StudentIdNumber,
            gr.Student.User.FullName,
            gr.ContinuousAssessmentScore,
            gr.ExamScore,
            gr.FinalScore,
            gr.IsLocked || gr.ContinuousAssessmentScore > 0 || gr.ExamScore > 0 ? gr.FinalLetterGrade : "",
            gr.GradePoints,
            gr.IsLocked)).ToList();

        return new SectionGradebookDto(
            section.Id,
            section.Course.Code,
            section.SectionNumber,
            isLocked,
            submittedAt,
            studentEntries);
    }

    public async Task<List<SectionMaterialDto>> Handle(GetSectionMaterialsQuery request, CancellationToken cancellationToken)
    {
        return await _dbContext.CourseModules
            .AsNoTracking()
            .Include(m => m.Attachments)
            .Where(m => m.CourseSectionId == request.CourseSectionId)
            .OrderBy(m => m.DisplayOrder)
            .Select(m => new SectionMaterialDto(
                m.Id,
                m.Title,
                m.Description,
                m.DisplayOrder,
                m.Attachments.Select(a => new MaterialAttachmentDto(
                    a.Id,
                    a.OriginalFileName,
                    a.StorageUrl,
                    a.FileSizeBytes,
                    a.ContentType)).ToList()))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AssignmentSubmissionDetailDto>> Handle(GetAssignmentSubmissionsQuery request, CancellationToken cancellationToken)
    {
        return await _dbContext.AssignmentSubmissions
            .AsNoTracking()
            .Include(sub => sub.Student)
                .ThenInclude(s => s.User)
            .Where(sub => sub.AssignmentId == request.AssignmentId)
            .OrderByDescending(sub => sub.SubmittedAtUtc)
            .Select(sub => new AssignmentSubmissionDetailDto(
                sub.Id,
                sub.AssignmentId,
                sub.StudentId,
                sub.Student.StudentIdNumber,
                sub.Student.User.FullName,
                sub.SubmittedAtUtc,
                sub.FileAttachmentUrl,
                sub.OriginalFileName,
                sub.Score,
                sub.FeedbackHtml,
                sub.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<FacultyLeaveRequestDto>> Handle(GetFacultyLeaveHistoryQuery request, CancellationToken cancellationToken)
    {
        return await _dbContext.FacultyLeaveRequests
            .AsNoTracking()
            .Include(lr => lr.SubstituteFacultyUser)
            .Where(lr => lr.FacultyUserId == request.FacultyUserId)
            .OrderByDescending(lr => lr.CreatedAtUtc)
            .Select(lr => new FacultyLeaveRequestDto(
                lr.Id,
                lr.LeaveType,
                lr.StartDate,
                lr.EndDate,
                lr.Reason,
                lr.SubstituteFacultyUser != null ? lr.SubstituteFacultyUser.FullName : null,
                lr.Status,
                lr.ChairDecisionNotes,
                lr.DeanDecisionNotes,
                lr.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }
}
