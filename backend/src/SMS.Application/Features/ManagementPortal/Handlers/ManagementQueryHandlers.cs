using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.ManagementPortal.DTOs;
using SMS.Application.Features.ManagementPortal.Queries;
using SMS.Domain.Enums;

namespace SMS.Application.Features.ManagementPortal.Handlers;

public class ManagementQueryHandlers :
    IRequestHandler<GetExecutiveDashboardQuery, ExecutiveDashboardDto>,
    IRequestHandler<GetFacultyWorkloadSummaryQuery, List<FacultyWorkloadDto>>,
    IRequestHandler<GetPendingLeaveApprovalsQuery, SMS.Application.Common.Paged<PendingApprovalSummaryDto>>
{
    private readonly ISMSDbContext _dbContext;

    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public ManagementQueryHandlers(ISMSDbContext dbContext, SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _institution = institution;
    }

    public async Task<ExecutiveDashboardDto> Handle(GetExecutiveDashboardQuery request, CancellationToken cancellationToken)
    {
        int totalStudents = await _dbContext.Students.CountAsync(cancellationToken);
        int totalFaculty = await _dbContext.FacultyProfiles.CountAsync(cancellationToken);
        int totalSections = await _dbContext.CourseSections.CountAsync(cancellationToken);

        // Revenue calculations
        var invoices = await _dbContext.StudentInvoices
            .AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Cancelled)
            .ToListAsync(cancellationToken);

        decimal totalBilled = invoices.Sum(i => i.TotalTuition.Amount + i.TotalLabFees.Amount + i.TotalRegistrationFees.Amount + i.TotalLatePenalties.Amount);
        decimal totalWaived = invoices.Sum(i => i.TotalDiscounts.Amount);
        decimal netBilled = totalBilled - totalWaived;
        decimal totalCollected = invoices.Sum(i => i.AmountPaid.Amount);
        decimal collectionRate = netBilled > 0 ? Math.Round((totalCollected / netBilled) * 100m, 2) : 100.00m;

        // Pass/Fail metrics
        var allGrades = await _dbContext.GradeRecords
            .AsNoTracking()
            .Include(gr => gr.CourseSection).ThenInclude(cs => cs.Course)
            .Include(gr => gr.CourseSection).ThenInclude(cs => cs.Instructor)
            .Where(gr => gr.IsLocked)
            .ToListAsync(cancellationToken);

        // A university passes a course with any letter above F. A school has no letters: a subject mark passes at the pass mark.
        var settings = _institution == null ? null : await _institution.GetAsync(cancellationToken);
        bool school = settings?.Mode == InstitutionMode.K12;
        decimal passMark = settings?.PromotionPassMark ?? 50m;
        bool Passed(SMS.Domain.Entities.Coursework.GradeRecord g) => school ? g.FinalScore >= passMark : g.GradePoints > 0m;
        bool High(SMS.Domain.Entities.Coursework.GradeRecord g) => school ? g.FinalScore >= 85m : g.FinalLetterGrade == "A" || g.FinalLetterGrade == "A+";

        int totalRecordedGrades = allGrades.Count;
        int passingGrades = allGrades.Count(Passed);
        decimal overallPassRate = totalRecordedGrades > 0 ? Math.Round(((decimal)passingGrades / totalRecordedGrades) * 100m, 2) : 100.00m;

        // Department performance
        var departments = await _dbContext.Departments
            .AsNoTracking()
            .Include(d => d.Programs)
            .Include(d => d.Courses)
            .ToListAsync(cancellationToken);

        var deptPerformanceList = new List<DepartmentPerformanceDto>();
        foreach (var dept in departments)
        {
            var progIds = dept.Programs.Select(p => p.Id).ToList();
            var deptStudents = await _dbContext.Students
                .AsNoTracking()
                .Where(s => progIds.Contains(s.ProgramId))
                .ToListAsync(cancellationToken);

            int facultyCount = await _dbContext.FacultyProfiles
                .CountAsync(fp => fp.DepartmentId == dept.Id, cancellationToken);

            var courseIds = dept.Courses.Select(c => c.Id).ToList();
            int sectionsCount = await _dbContext.CourseSections
                .CountAsync(cs => courseIds.Contains(cs.CourseId), cancellationToken);

            decimal avgGpa = deptStudents.Count > 0 ? Math.Round(deptStudents.Average(s => s.CumulativeGpa), 2) : 0.00m;

            var deptGrades = allGrades.Where(g => courseIds.Contains(g.CourseSection.CourseId)).ToList();
            int deptPassing = deptGrades.Count(Passed);
            decimal deptPassRate = deptGrades.Count > 0 ? Math.Round(((decimal)deptPassing / deptGrades.Count) * 100m, 2) : 100.00m;

            deptPerformanceList.Add(new DepartmentPerformanceDto(
                dept.Id,
                dept.Code,
                dept.Name,
                deptStudents.Count,
                facultyCount,
                sectionsCount,
                avgGpa,
                deptPassRate));
        }

        // Anomaly Detection: Sections with high failure rate (>30%) or grade inflation (>75% A/A+)
        var sectionGradesGrouped = allGrades.GroupBy(g => g.CourseSectionId).ToList();
        var anomalies = new List<GradeAnomalyDto>();

        foreach (var grp in sectionGradesGrouped)
        {
            if (grp.Count() < 5) continue; // Minimum sample size for statistical relevance

            int count = grp.Count();
            int failures = grp.Count(g => !Passed(g));
            int highGrades = grp.Count(High);

            decimal failureRate = Math.Round(((decimal)failures / count) * 100m, 2);
            decimal highGradeRate = Math.Round(((decimal)highGrades / count) * 100m, 2);

            var first = grp.First();
            string code = first.CourseSection?.Course?.Code ?? "COURSE";
            string secNum = first.CourseSection?.SectionNumber ?? "01";
            string instructor = first.CourseSection?.Instructor?.FullName ?? "Instructor";

            if (failureRate >= 30.00m)
            {
                anomalies.Add(new GradeAnomalyDto(
                    grp.Key,
                    code,
                    secNum,
                    instructor,
                    count,
                    failureRate,
                    highGradeRate,
                    "HighFailureRate",
                    $"Section exhibits high failure rate ({failureRate}%). Review examination criteria."));
            }
            else if (highGradeRate >= 75.00m)
            {
                anomalies.Add(new GradeAnomalyDto(
                    grp.Key,
                    code,
                    secNum,
                    instructor,
                    count,
                    failureRate,
                    highGradeRate,
                    "GradeInflation",
                    $"Section exhibits potential grade inflation ({highGradeRate}% A/A+). Audit assessment rubrics."));
            }
        }

        // Pending approvals summary
        var pendingLeaves = await _dbContext.FacultyLeaveRequests
            .AsNoTracking()
            .Include(lr => lr.FacultyUser)
            .Where(lr => lr.Status == ApprovalStatus.Pending)
            .Take(5)
            .Select(lr => new PendingApprovalSummaryDto(
                lr.Id,
                "FacultyLeave",
                lr.FacultyUser.FullName,
                $"Leave Request: {lr.LeaveType} ({lr.StartDate:MM/dd} - {lr.EndDate:MM/dd})",
                lr.CreatedAtUtc,
                lr.ChairReviewedAtUtc == null ? "Chair Review" : "Dean Review"))
            .ToListAsync(cancellationToken);

        var pendingGradeChanges = await _dbContext.GradeChangeRequests
            .AsNoTracking()
            .Include(gcr => gcr.Teacher)
            .Where(gcr => gcr.Status == ApprovalStatus.Pending)
            .Take(5)
            .Select(gcr => new PendingApprovalSummaryDto(
                gcr.Id,
                "GradeChange",
                gcr.Teacher.FullName,
                $"Grade change from {gcr.OldGrade} ({gcr.OldScore}) to {gcr.NewGrade} ({gcr.NewScore})",
                gcr.CreatedAtUtc,
                "Registrar/Dean Approval"))
            .ToListAsync(cancellationToken);

        var pendingApprovals = pendingLeaves.Concat(pendingGradeChanges).OrderByDescending(p => p.SubmittedAtUtc).ToList();

        return new ExecutiveDashboardDto(
            totalStudents,
            totalFaculty,
            totalSections,
            totalBilled,
            totalCollected,
            collectionRate,
            overallPassRate,
            deptPerformanceList,
            anomalies,
            pendingApprovals);
    }

    public async Task<List<FacultyWorkloadDto>> Handle(GetFacultyWorkloadSummaryQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.FacultyProfiles
            .AsNoTracking()
            .Include(fp => fp.User)
            .Include(fp => fp.Department)
            .AsQueryable();

        if (request.DepartmentId.HasValue)
        {
            query = query.Where(fp => fp.DepartmentId == request.DepartmentId.Value);
        }

        var profiles = await query.ToListAsync(cancellationToken);
        var workloadList = new List<FacultyWorkloadDto>();
        // K-12: subject classes exist in both semesters, so the load is the current semester's (otherwise it doubles).
        Guid? schoolSemester = _institution == null ? null
            : await SMS.Application.Features.Classes.ClassRules.SchoolListingSemesterAsync(_dbContext, _institution, cancellationToken);

        foreach (var fp in profiles)
        {
            var sections = await _dbContext.CourseSections
                .AsNoTracking()
                .Include(cs => cs.Course)
                .Where(cs => cs.InstructorId == fp.UserId)
                .Where(cs => schoolSemester == null || cs.SemesterId == schoolSemester)
                .ToListAsync(cancellationToken);

            int assignedCredits = sections.Sum(cs => cs.Course.Credits);
            bool isOverloaded = assignedCredits > fp.MaxTeachingLoadCredits;

            var sectionBriefs = sections.Select(cs => new AssignedCourseSectionBriefDto(
                cs.Id,
                cs.Course.Code,
                cs.Course.Title,
                cs.SectionNumber,
                cs.Course.Credits,
                cs.CurrentEnrollment)).ToList();

            workloadList.Add(new FacultyWorkloadDto(
                fp.UserId,
                fp.User.FullName,
                fp.Title,
                fp.Department.Name,
                fp.MaxTeachingLoadCredits,
                assignedCredits,
                sections.Count,
                isOverloaded,
                sectionBriefs));
        }

        return workloadList;
    }

    public async Task<SMS.Application.Common.Paged<PendingApprovalSummaryDto>> Handle(GetPendingLeaveApprovalsQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.FacultyLeaveRequests
            .AsNoTracking()
            .Include(lr => lr.FacultyUser)
            .Where(lr => lr.Status == ApprovalStatus.Pending);

        if (request.IsDean)
        {
            // Dean reviews requests that have already been reviewed and approved by the department chair
            query = query.Where(lr => lr.ChairReviewedAtUtc != null);
        }
        else
        {
            // Chair reviews requests awaiting first-tier decision
            query = query.Where(lr => lr.ChairReviewedAtUtc == null);
        }

        var projected = query.OrderBy(lr => lr.CreatedAtUtc).ThenBy(lr => lr.Id).Select(lr => new PendingApprovalSummaryDto(
            lr.Id,
            "FacultyLeave",
            lr.FacultyUser.FullName,
            $"{lr.LeaveType} Leave ({lr.StartDate:yyyy-MM-dd} - {lr.EndDate:yyyy-MM-dd}): {lr.Reason}",
            lr.CreatedAtUtc,
            request.IsDean ? "Dean Final Approval" : "Chair First-Tier Review"));
        return await SMS.Application.Common.PagingExtensions.ToPagedAsync(projected, request.Page, cancellationToken);
    }
}
