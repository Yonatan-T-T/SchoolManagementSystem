using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.StudentPortal.DTOs;
using SMS.Application.Features.StudentPortal.Queries;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.StudentPortal.Handlers;

public class StudentQueryHandlers :
    IRequestHandler<GetStudentDashboardQuery, StudentDashboardDto>,
    IRequestHandler<GetAvailableCourseSectionsQuery, List<CourseRegistrationPreviewDto>>,
    IRequestHandler<GetStudentEnrollmentsQuery, List<EnrolledSectionSummaryDto>>,
    IRequestHandler<GetStudentGradesQuery, StudentGradeReportDto>,
    IRequestHandler<GetOfficialTranscriptQuery, VerifiableTranscriptDto>,
    IRequestHandler<GetCourseModulesQuery, List<CourseModuleDto>>,
    IRequestHandler<GetStudentInvoicesQuery, List<StudentInvoiceDto>>,
    IRequestHandler<GetStudentPaymentsQuery, List<StudentPaymentDto>>,
    IRequestHandler<GetStudentExamsQuery, List<StudentExamListItemDto>>,
    IRequestHandler<GetStudentAssignmentsQuery, List<StudentAssignmentDto>>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ICurrentUserService? _currentUserService;

    private readonly IDocumentSigner _signer;

    private readonly IInstitutionSettingsProvider? _institution;

    public StudentQueryHandlers(ISMSDbContext dbContext, IDocumentSigner signer, ICurrentUserService? currentUserService = null, IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _signer = signer;
        _currentUserService = currentUserService;
        _institution = institution;
    }

    /// <summary>K-12: the current semester, to which "my subjects" lists are limited. Null for a university.</summary>
    private Task<Guid?> SchoolSemesterAsync(CancellationToken ct) =>
        _institution == null ? Task.FromResult<Guid?>(null) : SMS.Application.Features.Classes.ClassRules.SchoolListingSemesterAsync(_dbContext, _institution, ct);

    private void EnsureStudentOwnership(Guid targetStudentId)
    {
        if (_currentUserService != null && _currentUserService.IsAuthenticated && _currentUserService.IsInRole("Student"))
        {
            if (_currentUserService.StudentId.HasValue && _currentUserService.StudentId.Value != targetStudentId)
            {
                throw new ForbiddenAccessException($"Access Denied: You cannot view records for another student ({targetStudentId}).");
            }
        }
    }

    public async Task<StudentDashboardDto> Handle(GetStudentDashboardQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var student = await _dbContext.Students
            .Include(s => s.User)
            .Include(s => s.Program)
                .ThenInclude(p => p.Department)
            .Include(s => s.AcademicHolds)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student with ID {request.StudentId} not found.");

        // Active financial hold if any
        var activeFinHold = await _dbContext.FinancialHolds
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.StudentId == student.Id && h.IsActive, cancellationToken);

        // Active financial account
        var finAccount = await _dbContext.FinancialAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(fa => fa.StudentId == student.Id, cancellationToken);

        // Active enrollments (a K-12 pupil's current semester only)
        var schoolSemester = await SchoolSemesterAsync(cancellationToken);
        var activeEnrollments = await _dbContext.Enrollments
            .AsNoTracking()
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Instructor)
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Enrolled)
            .Where(e => schoolSemester == null || e.CourseSection.SemesterId == schoolSemester)
            .Select(e => new EnrolledSectionSummaryDto(
                e.Id,
                e.CourseSectionId,
                e.CourseSection.Course.Code,
                e.CourseSection.Course.Title,
                e.CourseSection.Course.Credits,
                e.CourseSection.SectionNumber,
                e.CourseSection.Instructor != null ? e.CourseSection.Instructor.FullName : "TBA",
                e.CourseSection.ScheduleDays,
                e.CourseSection.StartTime,
                e.CourseSection.EndTime,
                e.CourseSection.RoomNumber,
                e.Status))
            .ToListAsync(cancellationToken);

        var sectionIds = activeEnrollments.Select(e => e.CourseSectionId).ToList();

        // Upcoming assignments
        var upcomingAssignments = await _dbContext.Assignments
            .AsNoTracking()
            .Include(a => a.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Where(a => sectionIds.Contains(a.CourseSectionId) && a.DueDateUtc >= DateTime.UtcNow)
            .OrderBy(a => a.DueDateUtc)
            .Take(5)
            .Select(a => new UpcomingDeadlineDto(
                a.Id,
                a.Title,
                a.CourseSection.Course.Code,
                "Assignment",
                a.DueDateUtc,
                _dbContext.AssignmentSubmissions.Any(sub => sub.AssignmentId == a.Id && sub.StudentId == student.Id)))
            .ToListAsync(cancellationToken);

        // Published exams still open to this student (not yet sat) also count as deadlines.
        var nowUtc = DateTime.UtcNow;
        var upcomingExams = await _dbContext.Exams
            .AsNoTracking()
            .Where(e => sectionIds.Contains(e.CourseSectionId) && e.IsPublished && e.EndWindowUtc >= nowUtc)
            .OrderBy(e => e.EndWindowUtc)
            .Take(5)
            .Select(e => new UpcomingDeadlineDto(
                e.Id,
                e.Title,
                e.CourseSection.Course.Code,
                "Exam",
                e.EndWindowUtc,
                _dbContext.ExamSittings.Any(s => s.ExamId == e.Id && s.StudentId == student.Id && s.Status != ExamSittingStatus.InProgress)))
            .ToListAsync(cancellationToken);
        upcomingAssignments = upcomingAssignments.Concat(upcomingExams).OrderBy(d => d.DueDateUtc).Take(8).ToList();

        var announcements = await _dbContext.CourseAnnouncements
            .AsNoTracking()
            .Where(a => sectionIds.Contains(a.CourseSectionId))
            .OrderByDescending(a => a.IsPinned).ThenByDescending(a => a.CreatedAtUtc)
            .Take(10)
            .Select(a => new StudentAnnouncementSummaryDto(
                a.Id,
                a.Title,
                a.ContentHtml,
                a.CourseSection.Course.Code,
                a.Author.FullName,
                a.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        var activeAcadHold = student.AcademicHolds.FirstOrDefault(h => h.IsActive);

        return new StudentDashboardDto(
            student.Id,
            student.StudentIdNumber,
            student.User.FullName,
            student.Program.Name,
            student.Program.Department.Name,
            student.AcademicStanding,
            student.CumulativeGpa,
            student.TotalCreditsEarned,
            student.HasActiveFinancialHold,
            student.HasActiveAcademicHold,
            activeFinHold?.Reason,
            activeAcadHold?.Reason,
            finAccount?.CurrentBalance.Amount ?? 0m,
            activeEnrollments,
            upcomingAssignments,
            announcements);
    }

    public async Task<List<CourseRegistrationPreviewDto>> Handle(GetAvailableCourseSectionsQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var student = await _dbContext.Students
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student with ID {request.StudentId} not found.");

        var sections = await _dbContext.CourseSections
            .AsNoTracking()
            .Include(cs => cs.Course)
                .ThenInclude(c => c.Prerequisites)
            .Include(cs => cs.Instructor)
            .Where(cs => cs.SemesterId == request.SemesterId)
            .ToListAsync(cancellationToken);

        var pastCompletedCourseIds = await _dbContext.Enrollments
            .AsNoTracking()
            .Include(e => e.GradeRecord)
            .Include(e => e.CourseSection)
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Completed && e.GradeRecord != null && e.GradeRecord.GradePoints > 0m)
            .Select(e => e.CourseSection.CourseId)
            .ToListAsync(cancellationToken);

        var currentEnrollmentSectionIds = await _dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Enrolled)
            .Select(e => e.CourseSectionId)
            .ToListAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var sectionIdList = sections.Select(x => x.Id).ToList();
        var liveOffers = await _dbContext.WaitlistEntries.AsNoTracking()
            .Where(w => sectionIdList.Contains(w.CourseSectionId) && w.Status == SMS.Domain.Entities.Students.WaitlistStatus.Offered && w.OfferExpiresAtUtc > nowUtc)
            .Select(w => new { w.CourseSectionId, w.StudentId }).ToListAsync(cancellationToken);
        var previewList = new List<CourseRegistrationPreviewDto>();

        foreach (var cs in sections)
        {
            bool isEligible = true;
            string? ineligibilityReason = null;

            if (student.HasActiveFinancialHold)
            {
                isEligible = false;
                ineligibilityReason = "Active financial hold blocks registration. Settle outstanding fees.";
            }
            else if (student.HasActiveAcademicHold)
            {
                isEligible = false;
                ineligibilityReason = "Active academic hold blocks registration.";
            }
            else if (currentEnrollmentSectionIds.Contains(cs.Id))
            {
                isEligible = false;
                ineligibilityReason = "Already enrolled in this course section.";
            }
            else if (pastCompletedCourseIds.Contains(cs.CourseId))
            {
                isEligible = false;
                ineligibilityReason = "You have already passed this course.";
            }
            else if (!cs.HasSeatsAvailable)
            {
                isEligible = false;
                ineligibilityReason = "Section is currently at maximum capacity.";
            }
            else
            {
                // Check prerequisites
                foreach (var prereq in cs.Course.Prerequisites)
                {
                    if (prereq.Type == PrerequisiteType.HardPrerequisite && !pastCompletedCourseIds.Contains(prereq.PrerequisiteCourseId))
                    {
                        isEligible = false;
                        ineligibilityReason = $"Missing prerequisite requirement.";
                        break;
                    }
                }
            }

            previewList.Add(new CourseRegistrationPreviewDto(
                cs.Id,
                cs.Course.Code,
                cs.Course.Title,
                cs.SectionNumber,
                cs.Course.Credits,
                cs.Instructor != null ? cs.Instructor.FullName : "TBA",
                cs.ScheduleDays,
                cs.StartTime,
                cs.EndTime,
                cs.RoomNumber,
                Math.Max(0, cs.MaxCapacity - cs.CurrentEnrollment - liveOffers.Count(o => o.CourseSectionId == cs.Id && o.StudentId != student.Id)),
                isEligible,
                ineligibilityReason));
        }

        return previewList;
    }

    public async Task<List<EnrolledSectionSummaryDto>> Handle(GetStudentEnrollmentsQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var query = _dbContext.Enrollments
            .AsNoTracking()
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Instructor)
            .Where(e => e.StudentId == request.StudentId);

        var semesterId = request.SemesterId ?? await SchoolSemesterAsync(cancellationToken);
        if (semesterId.HasValue)
        {
            query = query.Where(e => e.CourseSection.SemesterId == semesterId.Value);
        }

        return await query.Select(e => new EnrolledSectionSummaryDto(
            e.Id,
            e.CourseSectionId,
            e.CourseSection.Course.Code,
            e.CourseSection.Course.Title,
            e.CourseSection.Course.Credits,
            e.CourseSection.SectionNumber,
            e.CourseSection.Instructor != null ? e.CourseSection.Instructor.FullName : "TBA",
            e.CourseSection.ScheduleDays,
            e.CourseSection.StartTime,
            e.CourseSection.EndTime,
            e.CourseSection.RoomNumber,
            e.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<StudentGradeReportDto> Handle(GetStudentGradesQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var student = await _dbContext.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student {request.StudentId} not found.");

        // K-12: a school that holds report cards while fees are unpaid holds the marks from the family too (staff still see them).
        var settings = _institution == null ? null : await _institution.GetAsync(cancellationToken);
        bool school = settings?.Mode == InstitutionMode.K12;
        bool familyCaller = _currentUserService != null && (_currentUserService.IsInRole("Student") || _currentUserService.IsInRole("Guardian"));
        if (school && settings!.HoldReportCardForUnpaidFees && student.HasActiveFinancialHold && familyCaller)
            return new StudentGradeReportDto(student.Id, student.StudentIdNumber, student.User.FullName, student.CumulativeGpa, student.TotalCreditsEarned, new List<SemesterGradeRecordDto>());
        // A university passes a course with any letter above F; a school (no letters) at the pass mark.
        decimal passMark = settings?.PromotionPassMark ?? 50m;

        var enrollments = await _dbContext.Enrollments
            .AsNoTracking()
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Semester)
            .Include(e => e.GradeRecord)
            // A grade is part of the record only once the registrar has posted it. Drafts and submitted-but-unposted grades stay private.
            .Where(e => e.StudentId == student.Id && e.GradeRecord != null && e.GradeRecord.ApprovedByRegistrarAtUtc != null)
            .ToListAsync(cancellationToken);

        var semesterGroups = enrollments
            // Grouped by id: the query does not track entities, so each row carries its own copy of the semester.
            .GroupBy(e => e.CourseSection.SemesterId)
            .OrderBy(g => g.First().CourseSection.Semester.StartDate)
            .Select(g =>
            {
                var semester = g.First().CourseSection.Semester;
                var courses = g.Select(e => new CourseGradeItemDto(
                    e.CourseSection.Course.Code,
                    e.CourseSection.Course.Title,
                    e.CourseSection.Course.Credits,
                    e.GradeRecord!.ContinuousAssessmentScore,
                    e.GradeRecord.ExamScore,
                    e.GradeRecord.FinalScore,
                    e.GradeRecord.FinalLetterGrade,
                    e.GradeRecord.GradePoints,
                    school ? e.GradeRecord.FinalScore >= passMark : e.GradeRecord.GradePoints > 0m)).ToList();

                int creditsAttempted = courses.Sum(c => c.Credits);
                int creditsEarned = courses.Where(c => c.IsPassed).Sum(c => c.Credits);
                decimal weightedPoints = courses.Sum(c => c.GradePoints * c.Credits);
                decimal semesterGpa = creditsAttempted > 0 ? Math.Round(weightedPoints / creditsAttempted, 2) : 0.00m;

                return new SemesterGradeRecordDto(
                    semester.Id,
                    semester.Name,
                    semesterGpa,
                    creditsAttempted,
                    creditsEarned,
                    courses);
            }).ToList();

        return new StudentGradeReportDto(
            student.Id,
            student.StudentIdNumber,
            student.User.FullName,
            student.CumulativeGpa,
            student.TotalCreditsEarned,
            semesterGroups);
    }

    public async Task<VerifiableTranscriptDto> Handle(GetOfficialTranscriptQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var student = await _dbContext.Students
            .Include(s => s.User)
            .Include(s => s.Program)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student {request.StudentId} not found.");

        // DEFENSE-IN-DEPTH: Official transcript issuance is strictly blocked by financial hold
        if (student.HasActiveFinancialHold)
        {
            throw new InvalidOperationException("Official Transcript Issuance Blocked: The student has an outstanding financial hold. Settle overdue tuition to release holds.");
        }

        var gradeReport = await Handle(new GetStudentGradesQuery(student.Id), cancellationToken);

        // Record what was issued so anyone holding the paper can verify the code (same facts => same code).
        var facts = new SortedDictionary<string, string>
        {
            ["studentId"] = student.Id.ToString(),
            ["studentNumber"] = student.StudentIdNumber,
            ["name"] = student.User.FullName,
            ["program"] = student.Program.Name,
            ["cumulativeGpa"] = student.CumulativeGpa.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            ["creditsEarned"] = student.TotalCreditsEarned.ToString(),
            ["standing"] = student.AcademicStanding.ToString(),
            ["semesters"] = gradeReport.Semesters.Count.ToString(),
            ["courses"] = gradeReport.Semesters.Sum(sm => sm.Courses.Count).ToString(),
        };
        var (verificationCode, issuedAt) = await SMS.Application.Features.Documents.DocumentIssuer.IssueAsync(
            _dbContext, _signer, SMS.Domain.Entities.Students.DocumentType.Transcript, student.Id, _currentUserService?.UserId, facts, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        string signature = (await _dbContext.IssuedDocuments.AsNoTracking().FirstAsync(d => d.Code == verificationCode, cancellationToken)).Signature;

        return new VerifiableTranscriptDto(
            student.Id,
            student.StudentIdNumber,
            student.User.FullName,
            student.Program.Name,
            issuedAt,
            verificationCode,
            signature,
            student.CumulativeGpa,
            student.TotalCreditsEarned,
            student.AcademicStanding,
            gradeReport.Semesters);
    }

    public async Task<List<CourseModuleDto>> Handle(GetCourseModulesQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        return await _dbContext.CourseModules
            .AsNoTracking()
            .Include(m => m.Attachments)
            .Where(m => m.CourseSectionId == request.CourseSectionId)
            .OrderBy(m => m.DisplayOrder)
            .Select(m => new CourseModuleDto(
                m.Id,
                m.Title,
                m.Description,
                m.DisplayOrder,
                m.Attachments.Select(a => new ModuleAttachmentDto(
                    a.Id,
                    a.OriginalFileName,
                    a.StorageUrl,
                    a.FileSizeBytes,
                    a.ContentType)).ToList()))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StudentInvoiceDto>> Handle(GetStudentInvoicesQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var invoices = await _dbContext.StudentInvoices
            .AsNoTracking()
            .Include(i => i.Semester)
            .Include(i => i.LineItems)
            .Where(i => i.StudentId == request.StudentId)
            .OrderByDescending(i => i.BillingMonth).ThenByDescending(i => i.CreatedAtUtc)
            .Select(i => new StudentInvoiceDto(
                i.Id,
                i.InvoiceNumber,
                i.Semester.Name,
                i.NetAmountDue.Amount,
                i.AmountPaid.Amount,
                (i.NetAmountDue - i.AmountPaid).Amount,
                i.NetAmountDue.Currency,
                i.Status.ToString(),
                i.DueDate.ToDateTime(TimeOnly.MinValue),
                i.LineItems.Select(li => new InvoiceLineItemDto(
                    li.Id,
                    li.Description,
                    li.TotalAmount.Amount,
                    li.TotalAmount.Currency,
                    li.ItemType.ToString())).ToList(),
                i.BillingMonth))
            .ToListAsync(cancellationToken);

        return invoices
            .Select(i => i with { PeriodLabel = i.BillingMonth is { } m ? SMS.Application.Features.SchoolFees.SchoolFeeRules.MonthLabel(m) : i.SemesterName })
            .ToList();
    }

    public async Task<List<StudentPaymentDto>> Handle(GetStudentPaymentsQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        return await _dbContext.StudentPayments
            .AsNoTracking()
            .Where(p => p.StudentId == request.StudentId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new StudentPaymentDto(
                p.Id,
                p.SerialNumber,
                p.Amount.Amount,
                p.Amount.Currency,
                p.PaymentMethod.ToString(),
                p.Status.ToString(),
                p.CreatedAtUtc,
                p.UploadedReferenceNumber,
                p.RejectionReason))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StudentExamListItemDto>> Handle(GetStudentExamsQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var enrolledSectionIds = _dbContext.Enrollments
            .Where(e => e.StudentId == request.StudentId && e.Status == EnrollmentStatus.Enrolled)
            .Select(e => e.CourseSectionId);

        var exams = await _dbContext.Exams
            .AsNoTracking()
            .Where(e => e.IsPublished && enrolledSectionIds.Contains(e.CourseSectionId))
            .Select(e => new
            {
                e.Id,
                e.CourseSectionId,
                CourseCode = e.CourseSection.Course.Code,
                CourseTitle = e.CourseSection.Course.Title,
                e.Title,
                e.StartWindowUtc,
                e.EndWindowUtc,
                e.DurationMinutes,
                e.TotalMarks,
                Sitting = e.Sittings
                    .Where(s => s.StudentId == request.StudentId)
                    .Select(s => new { s.Id, s.Status, s.TotalScoreEarned })
                    .FirstOrDefault()
            })
            .OrderBy(e => e.StartWindowUtc)
            .ToListAsync(cancellationToken);

        DateTime now = DateTime.UtcNow;
        return exams.Select(e =>
        {
            string status;
            decimal? score = null;
            if (e.Sitting != null && e.Sitting.Status == ExamSittingStatus.InProgress)
            {
                status = "InProgress";
            }
            else if (e.Sitting != null)
            {
                status = "Submitted";
                score = e.Sitting.TotalScoreEarned;
            }
            else if (now < e.StartWindowUtc) status = "Upcoming";
            else if (now <= e.EndWindowUtc) status = "Open";
            else status = "Closed";

            return new StudentExamListItemDto(
                e.Id, e.CourseSectionId, e.CourseCode, e.CourseTitle, e.Title,
                e.StartWindowUtc, e.EndWindowUtc, e.DurationMinutes, e.TotalMarks,
                status, e.Sitting?.Id, score);
        }).ToList();
    }

    public async Task<List<StudentAssignmentDto>> Handle(GetStudentAssignmentsQuery request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var enrolledSectionIds = _dbContext.Enrollments
            .Where(e => e.StudentId == request.StudentId && e.Status == EnrollmentStatus.Enrolled)
            .Select(e => e.CourseSectionId);

        return await _dbContext.Assignments
            .AsNoTracking()
            .Where(a => enrolledSectionIds.Contains(a.CourseSectionId))
            .OrderBy(a => a.DueDateUtc)
            .Select(a => new StudentAssignmentDto(
                a.Id,
                a.CourseSectionId,
                a.CourseSection.Course.Code,
                a.CourseSection.Course.Title,
                a.Title,
                a.InstructionsHtml,
                a.MaxScore,
                a.DueDateUtc,
                a.AllowLateSubmission,
                a.Submissions.Where(s => s.StudentId == request.StudentId).Select(s => s.Status.ToString()).FirstOrDefault(),
                a.Submissions.Where(s => s.StudentId == request.StudentId).Select(s => (DateTime?)s.SubmittedAtUtc).FirstOrDefault(),
                a.Submissions.Where(s => s.StudentId == request.StudentId).Select(s => s.Score).FirstOrDefault(),
                a.Submissions.Where(s => s.StudentId == request.StudentId).Select(s => s.FeedbackHtml).FirstOrDefault()))
            .ToListAsync(cancellationToken);
    }
}
