using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.FacultyPortal.Commands;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FacultyPortal.Handlers;

public class FacultyCommandHandlers :
    IRequestHandler<UploadCourseMaterialCommand, Guid>,
    IRequestHandler<CreateCourseAnnouncementCommand, Guid>,
    IRequestHandler<CreateAssignmentCommand, Guid>,
    IRequestHandler<GradeAssignmentSubmissionCommand, bool>,
    IRequestHandler<CreateExamCommand, Guid>,
    IRequestHandler<PublishExamCommand, bool>,
    IRequestHandler<UpdateStudentGradeCommand, bool>,
    IRequestHandler<SubmitSectionGradesCommand, bool>,
    IRequestHandler<RequestGradeChangeCommand, Guid>,
    IRequestHandler<SubmitFacultyLeaveRequestCommand, Guid>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ICurrentUserService? _currentUserService;

    private readonly INotifier? _notifier;

    public FacultyCommandHandlers(ISMSDbContext dbContext, ICurrentUserService? currentUserService = null, INotifier? notifier = null)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _notifier = notifier;
    }

    /// <summary>Queue a notification for every actively enrolled student (saved with the caller's SaveChanges).</summary>
    private async Task NotifySectionAsync(Guid sectionId, string title, string message, CancellationToken ct)
    {
        if (_notifier == null) return;
        var userIds = await _dbContext.Enrollments
            .Where(e => e.CourseSectionId == sectionId && e.Status == EnrollmentStatus.Enrolled)
            .Select(e => e.Student.UserId)
            .ToListAsync(ct);
        foreach (var uid in userIds) _notifier.Notify(uid, title, message);
    }

    private void EnsureFacultyOwnership(Guid requestedFacultyUserId)
    {
        if (_currentUserService != null && _currentUserService.IsAuthenticated && _currentUserService.IsInRole("Teacher"))
        {
            var myFacultyId = _currentUserService.FacultyId ?? _currentUserService.UserId;
            if (myFacultyId.HasValue && myFacultyId.Value != requestedFacultyUserId)
            {
                throw new ForbiddenAccessException($"Access Denied: You cannot perform actions on behalf of another faculty member ({requestedFacultyUserId}).");
            }
        }
    }

    public async Task<Guid> Handle(UploadCourseMaterialCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var section = await _dbContext.CourseSections
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        if (section.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not assigned to instruct this course section.");

        if (!request.StorageUrl.StartsWith("/storage/uploads/", StringComparison.Ordinal) || request.StorageUrl.Contains(".."))
            throw new InvalidOperationException("Materials must be uploaded files.");

        var module = new CourseModule(request.CourseSectionId, request.Title, request.Description, request.DisplayOrder);
        _dbContext.CourseModules.Add(module);
        await _dbContext.SaveChangesAsync(cancellationToken);

        string storedFileName = $"{Guid.NewGuid():N}_{request.OriginalFileName}";
        var attachment = new ModuleAttachment(
            module.Id,
            request.OriginalFileName,
            storedFileName,
            request.ContentType,
            request.FileSizeBytes,
            request.StorageUrl);

        _dbContext.ModuleAttachments.Add(attachment);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return module.Id;
    }

    public async Task<Guid> Handle(CreateCourseAnnouncementCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var section = await _dbContext.CourseSections
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        if (section.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not assigned to instruct this course section.");

        var announcement = new CourseAnnouncement(
            request.CourseSectionId,
            request.Title,
            request.ContentHtml,
            request.FacultyUserId,
            request.IsPinned);

        _dbContext.CourseAnnouncements.Add(announcement);
        await NotifySectionAsync(section.Id, "New announcement", request.Title, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return announcement.Id;
    }

    public async Task<Guid> Handle(CreateAssignmentCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var section = await _dbContext.CourseSections
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        if (section.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not assigned to instruct this course section.");

        var assignment = new Assignment(
            request.CourseSectionId,
            request.Title,
            request.InstructionsHtml,
            request.MaxScore,
            request.WeightPercentage,
            request.DueDateUtc,
            request.AllowLateSubmission);

        _dbContext.Assignments.Add(assignment);
        await NotifySectionAsync(section.Id, "New assignment", $"{request.Title} is due {request.DueDateUtc:yyyy-MM-dd HH:mm} UTC.", cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return assignment.Id;
    }

    public async Task<bool> Handle(GradeAssignmentSubmissionCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var submission = await _dbContext.AssignmentSubmissions
            .Include(s => s.Assignment)
                .ThenInclude(a => a.CourseSection)
            .FirstOrDefaultAsync(s => s.Id == request.SubmissionId, cancellationToken);

        if (submission == null)
            throw new KeyNotFoundException("Assignment submission not found.");

        if (submission.Assignment.CourseSection.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not the assigned instructor for this course section.");

        submission.Grade(request.Score, request.FeedbackHtml, request.FacultyUserId);
        var studentUserId = await _dbContext.Students.Where(x => x.Id == submission.StudentId).Select(x => x.UserId).FirstOrDefaultAsync(cancellationToken);
        if (_notifier != null && studentUserId != Guid.Empty)
            _notifier.Notify(studentUserId, "Assignment graded", $"{submission.Assignment.Title}: {request.Score}/{submission.Assignment.MaxScore}.");
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<Guid> Handle(CreateExamCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var section = await _dbContext.CourseSections
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        if (section.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not the assigned instructor for this course section.");

        var exam = new Exam(
            request.CourseSectionId,
            request.Title,
            request.DescriptionHtml,
            request.DurationMinutes,
            request.StartWindowUtc,
            request.EndWindowUtc,
            request.TotalMarks,
            request.PassMarks,
            request.RandomizeQuestions);

        _dbContext.Exams.Add(exam);
        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var qDto in request.Questions)
        {
            var question = new ExamQuestion(
                exam.Id,
                qDto.QuestionNumber,
                qDto.QuestionTextHtml,
                qDto.QuestionType,
                qDto.Points);

            _dbContext.ExamQuestions.Add(question);
            await _dbContext.SaveChangesAsync(cancellationToken);

            foreach (var optDto in qDto.Options)
            {
                var option = new ExamQuestionOption(
                    question.Id,
                    optDto.OptionTextHtml,
                    optDto.IsCorrect,
                    optDto.DisplayOrder);

                _dbContext.ExamQuestionOptions.Add(option);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return exam.Id;
    }

    public async Task<bool> Handle(PublishExamCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var exam = await _dbContext.Exams
            .Include(e => e.CourseSection)
            .FirstOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken);

        if (exam == null)
            throw new KeyNotFoundException("Exam not found.");

        if (exam.CourseSection.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not the assigned instructor for this section.");

        bool wasPublished = exam.IsPublished;
        exam.Publish();
        if (!wasPublished)
            await NotifySectionAsync(exam.CourseSectionId, "Exam published", $"{exam.Title} is open {exam.StartWindowUtc:yyyy-MM-dd HH:mm} – {exam.EndWindowUtc:yyyy-MM-dd HH:mm} UTC.", cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> Handle(UpdateStudentGradeCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var gradeRecord = await _dbContext.GradeRecords
            .Include(gr => gr.CourseSection)
            .FirstOrDefaultAsync(gr => gr.Id == request.GradeRecordId, cancellationToken);

        if (gradeRecord == null)
            throw new KeyNotFoundException("Grade record not found.");

        if (gradeRecord.CourseSection.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not the assigned instructor for this section.");

        // Grade locking check: if already locked, throw exception
        if (gradeRecord.IsLocked)
        {
            throw new InvalidOperationException("Grade Lock Active: Final grades for this section have already been submitted to the Registrar. You must submit a formal Grade Change Request.");
        }

        gradeRecord.UpdateScores(request.ContinuousScore, request.ExamScore);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> Handle(SubmitSectionGradesCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var section = await _dbContext.CourseSections
            .FirstOrDefaultAsync(cs => cs.Id == request.CourseSectionId, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("Course section not found.");

        if (section.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not the assigned instructor for this section.");

        await SMS.Application.Features.Grades.GradePosting.EnsureRecordsAsync(_dbContext, section.Id, cancellationToken);
        var gradeRecords = await _dbContext.GradeRecords
            .Where(gr => gr.CourseSectionId == request.CourseSectionId
                && gr.Enrollment.Status != SMS.Domain.Enums.EnrollmentStatus.Dropped && gr.Enrollment.Status != SMS.Domain.Enums.EnrollmentStatus.Withdrawn)
            .ToListAsync(cancellationToken);

        if (gradeRecords.Count == 0)
            throw new InvalidOperationException("No student grade records found to submit.");
        if (gradeRecords.All(gr => gr.IsLocked))
            throw new InvalidOperationException("The grades for this section were already submitted to the Registrar.");

        foreach (var gr in gradeRecords)
        {
            gr.SubmitToRegistrar();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<Guid> Handle(RequestGradeChangeCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        var gradeRecord = await _dbContext.GradeRecords
            .Include(gr => gr.CourseSection)
            .FirstOrDefaultAsync(gr => gr.Id == request.GradeRecordId, cancellationToken);

        if (gradeRecord == null)
            throw new KeyNotFoundException("Grade record not found.");

        if (gradeRecord.CourseSection.InstructorId != request.FacultyUserId)
            throw new ForbiddenAccessException("Forbidden: You are not the assigned instructor for this section.");

        GradeRecord.ValidateComponents(request.ProposedContinuousScore, request.ProposedExamScore);
        if (!gradeRecord.IsLocked)
            throw new InvalidOperationException("This grade has not been submitted yet. Edit it in the gradebook instead of requesting a change.");
        if (await _dbContext.GradeChangeRequests.AnyAsync(r => r.GradeRecordId == gradeRecord.Id && r.Status == ApprovalStatus.Pending, cancellationToken))
            throw new InvalidOperationException("A change request for this grade is already awaiting review.");

        decimal newFinalScore = Math.Round(request.ProposedContinuousScore + request.ProposedExamScore, 2);
        var (newLetter, _) = GradeRecord.CalculateScale(newFinalScore);

        var changeRequest = new GradeChangeRequest(
            gradeRecord.Id,
            request.FacultyUserId,
            gradeRecord.FinalScore,
            newFinalScore,
            gradeRecord.FinalLetterGrade,
            newLetter,
            request.Justification,
            Math.Round(request.ProposedContinuousScore, 2),
            Math.Round(request.ProposedExamScore, 2));

        _dbContext.GradeChangeRequests.Add(changeRequest);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return changeRequest.Id;
    }

    public async Task<Guid> Handle(SubmitFacultyLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        EnsureFacultyOwnership(request.FacultyUserId);

        // The department comes from the faculty record, never from the request: leave must route to the instructor's own chair.
        var departmentId = await _dbContext.FacultyProfiles
            .Where(f => f.UserId == request.FacultyUserId).Select(f => (Guid?)f.DepartmentId).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("No faculty profile exists for this account.");

        var leaveRequest = new FacultyLeaveRequest(
            request.FacultyUserId,
            departmentId,
            request.LeaveType,
            request.StartDate,
            request.EndDate,
            request.Reason,
            request.SubstituteFacultyUserId);

        _dbContext.FacultyLeaveRequests.Add(leaveRequest);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return leaveRequest.Id;
    }
}
