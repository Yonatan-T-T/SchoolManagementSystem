using SMS.Application.Common.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.StudentPortal.DTOs;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.Events;
using SMS.Domain.ValueObjects;

namespace SMS.Application.Features.StudentPortal.Handlers;

public class StudentCommandHandlers :
    IRequestHandler<RegisterCoursesCommand, RegistrationResultDto>,
    IRequestHandler<DropCourseCommand, RegistrationResultDto>,
    IRequestHandler<SubmitAssignmentCommand, AssignmentSubmissionDto>,
    IRequestHandler<StartExamSittingCommand, ExamSittingDto>,
    IRequestHandler<SubmitExamAnswerCommand, bool>,
    IRequestHandler<FinishExamSittingCommand, decimal>,
    IRequestHandler<UploadDepositSlipCommand, Guid>
{
    private readonly ISMSDbContext _dbContext;
    private readonly ICurrentUserService? _currentUserService;
    private readonly SMS.Application.Features.Notifications.INotifier? _notifier;

    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public StudentCommandHandlers(
        ISMSDbContext dbContext,
        ICurrentUserService? currentUserService = null,
        SMS.Application.Features.Notifications.INotifier? notifier = null,
        SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _notifier = notifier;
        _institution = institution;
    }

    private void EnsureStudentOwnership(Guid targetStudentId)
    {
        if (_currentUserService != null && _currentUserService.IsAuthenticated && _currentUserService.IsInRole("Student"))
        {
            if (_currentUserService.StudentId.HasValue && _currentUserService.StudentId.Value != targetStudentId)
            {
                throw new ForbiddenAccessException($"Access Denied: You cannot modify records for student {targetStudentId}.");
            }
        }
    }

    public async Task<RegistrationResultDto> Handle(RegisterCoursesCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        if (request.CourseSectionIds == null || request.CourseSectionIds.Count == 0)
            throw new ArgumentException("No course sections selected for registration.");

        var student = await _dbContext.Students
            .Include(s => s.AcademicHolds)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student {request.StudentId} not found.");

        // RULE 1/2: Financial hold, academic hold, and suspended/dismissed standing all block registration
        if (student.HasActiveFinancialHold)
        {
            throw new InvalidOperationException("Registration Blocked: Active financial hold detected. All outstanding balances must be cleared before course enrollment.");
        }

        var conduct = await SMS.Application.Features.Discipline.DisciplineRules.RegistrationBlockAsync(_dbContext, student.Id, cancellationToken);
        if (conduct != null)
        {
            throw new InvalidOperationException(conduct.Sanction == SMS.Domain.Entities.Students.Sanction.Expulsion
                ? "Registration Blocked: a disciplinary decision prevents enrollment. Contact the Registrar."
                : $"Registration Blocked: you are suspended until {conduct.SanctionEnd:yyyy-MM-dd} following a disciplinary decision.");
        }

        if (student.HasActiveAcademicHold)
        {
            throw new InvalidOperationException("Registration Blocked: Active academic or disciplinary hold exists on this student record.");
        }

        if (!student.CanRegisterCourses)
        {
            throw new InvalidOperationException($"Registration Blocked: Academic standing is {student.AcademicStanding}.");
        }

        // Fetch selected sections
        var sections = await _dbContext.CourseSections
            .Include(cs => cs.Course)
                .ThenInclude(c => c.Prerequisites)
            .Include(cs => cs.Semester)
            .Where(cs => request.CourseSectionIds.Contains(cs.Id))
            .ToListAsync(cancellationToken);

        if (sections.Count != request.CourseSectionIds.Count)
            throw new KeyNotFoundException("One or more requested course sections were not found.");

        // Every rule below (registration window, credit cap, tariff) is evaluated for ONE semester, so a request may
        // not mix sections from different semesters: otherwise a closed semester's section would ride along unchecked.
        if (sections.Select(s => s.SemesterId).Distinct().Count() > 1)
            throw new InvalidOperationException("Register for one semester at a time: the selected sections belong to different semesters.");

        var semester = sections.First().Semester;
        DateTime nowUtc = DateTime.UtcNow;

        // RULE 3: Academic Calendar Registration Window Enforcement
        if (nowUtc < semester.RegistrationStartDateUtc || nowUtc > semester.RegistrationEndDateUtc)
        {
            throw new InvalidOperationException($"Registration is closed. Window: {semester.RegistrationStartDateUtc:yyyy-MM-dd} to {semester.RegistrationEndDateUtc:yyyy-MM-dd}.");
        }

        // Billing must be possible before anything is enrolled: fail early if no tariff is configured.
        var feeStructure = await FeeStructureResolver.ResolveAsync(_dbContext, student.ProgramId, semester.Id, cancellationToken);

        // Existing active enrollments for this semester
        var existingEnrollments = await _dbContext.Enrollments
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Where(e => e.StudentId == student.Id && e.CourseSection.SemesterId == semester.Id && e.Status == EnrollmentStatus.Enrolled)
            .ToListAsync(cancellationToken);

        int currentEnrolledCredits = existingEnrollments.Sum(e => e.CourseSection.Course.Credits);
        int newCredits = sections.Sum(s => s.Course.Credits);
        int totalCredits = currentEnrolledCredits + newCredits;

        // RULE 4: Maximum credit load, by standing/GPA (Student.MaxAllowedCredits) unless a dean approved an overload
        int maxAllowedCredits = student.MaxAllowedCredits;
        var overload = await _dbContext.CreditOverloadApprovals
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.StudentId == student.Id && a.SemesterId == semester.Id, cancellationToken);
        if (overload != null)
            maxAllowedCredits = Math.Max(maxAllowedCredits, overload.ApprovedMaxCredits);

        if (totalCredits > maxAllowedCredits)
        {
            throw new InvalidOperationException($"Credit load limit exceeded. Your academic standing ({student.AcademicStanding}) allows a maximum of {maxAllowedCredits} credits. Attempted total: {totalCredits} credits.");
        }

        // RULE 4b: Never enrolled twice in the same course in one semester
        var enrolledCourseIds = existingEnrollments.Select(e => e.CourseSection.CourseId).ToHashSet();
        foreach (var sec in sections)
        {
            if (enrolledCourseIds.Contains(sec.CourseId))
                throw new InvalidOperationException($"Already enrolled in {sec.Course.Code} this semester.");
        }
        if (sections.Select(sec => sec.CourseId).Distinct().Count() != sections.Count)
            throw new InvalidOperationException("The selection contains the same course more than once.");

        // RULE 5: Timetable / Schedule Clash Detection
        var allSections = existingEnrollments.Select(e => e.CourseSection).Concat(sections).ToList();
        for (int i = 0; i < allSections.Count; i++)
        {
            for (int j = i + 1; j < allSections.Count; j++)
            {
                var s1 = allSections[i];
                var s2 = allSections[j];

                bool shareDay = (s1.ScheduleDays & s2.ScheduleDays) != 0;
                if (shareDay)
                {
                    bool timeOverlap = s1.StartTime < s2.EndTime && s2.StartTime < s1.EndTime;
                    if (timeOverlap)
                    {
                        throw new InvalidOperationException($"Schedule Conflict: Section {s1.Course.Code}-{s1.SectionNumber} conflicts with {s2.Course.Code}-{s2.SectionNumber} on shared days.");
                    }
                }
            }
        }

        // RULE 6: Prerequisite completion with the required minimum grade
        var passedGrades = await _dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Completed && e.GradeRecord != null)
            .Select(e => new { e.CourseSection.CourseId, e.GradeRecord!.GradePoints })
            .ToListAsync(cancellationToken);
        var bestPointsByCourse = passedGrades
            .GroupBy(g => g.CourseId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.GradePoints));

        foreach (var sec in sections)
        {
            if (bestPointsByCourse.TryGetValue(sec.CourseId, out var already) && already > 0m)
                throw new InvalidOperationException($"You have already passed {sec.Course.Code}; it cannot be taken again.");
        }

        // Approved transfer credit mapped to a course counts as that course passed.
        var transferred = await _dbContext.TransferCredits.AsNoTracking()
            .Where(t => t.StudentId == student.Id && t.Status == SMS.Domain.Entities.Students.TransferCreditStatus.Approved && t.MappedCourseId != null)
            .Select(t => t.MappedCourseId!.Value).ToListAsync(cancellationToken);
        foreach (var tid in transferred) bestPointsByCourse[tid] = 4.0m;

        foreach (var sec in sections)
        {
            foreach (var prereq in sec.Course.Prerequisites.Where(p => p.Type == PrerequisiteType.HardPrerequisite))
            {
                decimal required = GradeRecord.PointsForLetter(prereq.MinimumGrade);
                bool satisfied = bestPointsByCourse.TryGetValue(prereq.PrerequisiteCourseId, out var earned) && earned >= required && earned > 0m;
                if (!satisfied)
                {
                    throw new InvalidOperationException($"Prerequisite Requirement Unmet: Course {sec.Course.Code} requires a prerequisite completed with at least a {prereq.MinimumGrade}.");
                }
            }
        }

        // RULE 7: Section Capacity & Seat Allocation
        var enrolledIds = new List<Guid>();
        foreach (var sec in sections)
        {
            // Seats held for other students' live waitlist offers are not up for grabs.
            int reserved = await SMS.Application.Features.Waitlist.WaitlistRules.ReservedSeatsAsync(_dbContext, sec.Id, student.Id, cancellationToken);
            if (sec.CurrentEnrollment + reserved >= sec.MaxCapacity)
            {
                throw new InvalidOperationException($"Section {sec.Course.Code}-{sec.SectionNumber} is at maximum capacity ({sec.MaxCapacity} seats).");
            }

            sec.IncrementEnrollment();
            var myWait = await _dbContext.WaitlistEntries.Where(w => w.StudentId == student.Id && w.CourseSectionId == sec.Id &&
                (w.Status == SMS.Domain.Entities.Students.WaitlistStatus.Waiting || w.Status == SMS.Domain.Entities.Students.WaitlistStatus.Offered)).ToListAsync(cancellationToken);
            foreach (var w in myWait) w.MarkEnrolled();
            var previous = await _dbContext.Enrollments.FirstOrDefaultAsync(e => e.StudentId == student.Id && e.CourseSectionId == sec.Id, cancellationToken);
            Enrollment enrollment;
            if (previous != null)
            {
                previous.Reactivate();
                enrollment = previous;
                if (!await _dbContext.GradeRecords.AnyAsync(g => g.EnrollmentId == previous.Id, cancellationToken))
                    _dbContext.GradeRecords.Add(new SMS.Domain.Entities.Coursework.GradeRecord(previous.Id, student.Id, sec.Id));
            }
            else
            {
                enrollment = new Enrollment(student.Id, sec.Id, semester.Id);
                _dbContext.Enrollments.Add(enrollment);
                _dbContext.GradeRecords.Add(new SMS.Domain.Entities.Coursework.GradeRecord(enrollment.Id, student.Id, sec.Id));
            }
            enrollment.AddDomainEvent(new CourseRegisteredEvent(student.Id, sec.Id, semester.Id, sec.Course.Credits));
            enrolledIds.Add(sec.Id);
        }

        // Commit enrollments and trigger dynamic tuition recalculation
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Tuition is posted to the invoice and ledger by CourseRegistrationDomainEventHandler (single billing path).
        decimal estimatedTuitionImpact = newCredits * feeStructure.PerCreditRate.Amount;

        return new RegistrationResultDto(
            Success: true,
            Message: $"Successfully registered for {sections.Count} course section(s). Total registered credits: {totalCredits}.",
            EnrolledSectionIds: enrolledIds,
            TotalCreditsRegistered: totalCredits,
            EstimatedTuitionImpact: estimatedTuitionImpact);
    }

    public async Task<RegistrationResultDto> Handle(DropCourseCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var enrollment = await _dbContext.Enrollments
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Semester)
            .FirstOrDefaultAsync(e => e.Id == request.EnrollmentId && e.StudentId == request.StudentId, cancellationToken);

        if (enrollment == null)
            throw new KeyNotFoundException("Enrollment record not found.");

        if (enrollment.Status != EnrollmentStatus.Enrolled)
            throw new InvalidOperationException($"Cannot drop course: Enrollment status is currently {enrollment.Status}.");

        var section = enrollment.CourseSection;
        var semester = section.Semester;
        DateTime nowUtc = DateTime.UtcNow;

        bool isWithinAddDrop = nowUtc <= semester.AddDropDeadlineUtc;

        decimal dropRate = 0m;
        if (isWithinAddDrop)
        {
            var studentProgramId = await _dbContext.Students
                .Where(st => st.Id == request.StudentId)
                .Select(st => st.ProgramId)
                .FirstAsync(cancellationToken);
            dropRate = (await FeeStructureResolver.ResolveAsync(_dbContext, studentProgramId, semester.Id, cancellationToken)).PerCreditRate.Amount;
        }

        if (isWithinAddDrop)
        {
            enrollment.Drop(request.Reason ?? "Student dropped during Add/Drop window");
            enrollment.AddDomainEvent(new CourseDroppedEvent(request.StudentId, section.Id, semester.Id, section.Course.Credits));
            section.DecrementEnrollment();
            await OfferFreedSeatAsync(section.Id, cancellationToken);
            // Tuition reversal is posted by CourseRegistrationDomainEventHandler (single billing path).
        }
        else
        {
            enrollment.Withdraw(request.Reason ?? "Student withdrawn after Add/Drop deadline");
            section.DecrementEnrollment();
            await OfferFreedSeatAsync(section.Id, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RegistrationResultDto(
            Success: true,
            Message: isWithinAddDrop ? "Course dropped successfully during Add/Drop window. Tuition charges reversed." : "Course withdrawn past Add/Drop deadline (recorded as W on transcript).",
            EnrolledSectionIds: new List<Guid> { section.Id },
            TotalCreditsRegistered: 0,
            EstimatedTuitionImpact: isWithinAddDrop ? -(section.Course.Credits * dropRate) : 0m);
    }

    /// <summary>A seat just opened: offer it to the next waitlisted student (saved with the caller's SaveChanges).</summary>
    private async Task OfferFreedSeatAsync(Guid sectionId, CancellationToken ct)
    {
        if (_notifier != null)
            await SMS.Application.Features.Waitlist.WaitlistRules.OfferFreeSeatsAsync(_dbContext, _notifier, sectionId, ct);
    }

    public async Task<AssignmentSubmissionDto> Handle(SubmitAssignmentCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var assignment = await _dbContext.Assignments
            .Include(a => a.CourseSection)
                .ThenInclude(cs => cs.Course)
            .FirstOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken);

        if (assignment == null)
            throw new KeyNotFoundException("Assignment not found.");

        bool isEnrolled = await _dbContext.Enrollments.AnyAsync(
            e => e.StudentId == request.StudentId && e.CourseSectionId == assignment.CourseSectionId && e.Status == EnrollmentStatus.Enrolled,
            cancellationToken);

        if (!isEnrolled)
            throw new ForbiddenAccessException("You are not actively enrolled in this course section.");

        bool isLate = DateTime.UtcNow > assignment.DueDateUtc;
        if (isLate && !assignment.AllowLateSubmission)
        {
            throw new InvalidOperationException($"Submission deadline passed on {assignment.DueDateUtc:yyyy-MM-dd HH:mm UTC}.");
        }

        if (request.FileSizeBytes > 25 * 1024 * 1024)
        {
            throw new InvalidOperationException("File size exceeds 25 MB limit.");
        }

        // Only files that went through the upload pipeline may be attached (blocks javascript:/external URLs).
        if (!request.FileUrl.StartsWith("/storage/uploads/", StringComparison.Ordinal) || request.FileUrl.Contains(".."))
            throw new InvalidOperationException("Submissions must be uploaded files.");

        if (await _dbContext.AssignmentSubmissions.AnyAsync(x => x.AssignmentId == request.AssignmentId && x.StudentId == request.StudentId, cancellationToken))
            throw new InvalidOperationException("You have already submitted this assignment.");

        string storedFileName = $"{Guid.NewGuid():N}_{request.FileName}";
        var submission = new AssignmentSubmission(
            request.AssignmentId,
            request.StudentId,
            request.FileUrl,
            storedFileName,
            request.FileName,
            null,
            isLate);

        _dbContext.AssignmentSubmissions.Add(submission);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AssignmentSubmissionDto(
            submission.Id,
            assignment.Id,
            assignment.Title,
            assignment.CourseSection.Course.Code,
            submission.SubmittedAtUtc,
            submission.FileAttachmentUrl,
            submission.OriginalFileName,
            submission.Score,
            submission.FeedbackHtml,
            submission.Status.ToString());
    }

    public async Task<ExamSittingDto> Handle(StartExamSittingCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var exam = await _dbContext.Exams
            .Include(e => e.CourseSection)
                .ThenInclude(cs => cs.Course)
            .Include(e => e.Questions)
                .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken);

        if (exam == null)
            throw new KeyNotFoundException("Exam not found.");

        if (!exam.IsPublished)
            throw new InvalidOperationException("Exam is not currently published.");

        var student = await _dbContext.Students.FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);
        // A school (K-12) decides what unpaid fees block, and never a pupil's exams; a university blocks exam sitting.
        bool school = _institution != null && (await _institution.GetAsync(cancellationToken)).Mode == InstitutionMode.K12;
        if (student != null && student.HasActiveFinancialHold && !school)
        {
            throw new InvalidOperationException("Examination Sitting Blocked: Active financial hold detected. Clear overdue balance to generate hall ticket and sit for exams.");
        }

        bool isEnrolled = await _dbContext.Enrollments.AnyAsync(
            e => e.StudentId == request.StudentId && e.CourseSectionId == exam.CourseSectionId && e.Status == EnrollmentStatus.Enrolled,
            cancellationToken);

        if (!isEnrolled)
            throw new ForbiddenAccessException("You are not actively enrolled in this course section.");

        var existingSitting = await _dbContext.ExamSittings
            .Include(s => s.Answers)
            .FirstOrDefaultAsync(s => s.ExamId == request.ExamId && s.StudentId == request.StudentId, cancellationToken);

        DateTime nowUtc = DateTime.UtcNow;

        if (existingSitting != null)
        {
            if (existingSitting.Status != ExamSittingStatus.InProgress)
            {
                throw new InvalidOperationException($"You have already submitted this exam with status: {existingSitting.Status}.");
            }

            if (existingSitting.IsExpired(nowUtc))
            {
                await AutoSubmitExpiredAsync(existingSitting.Id, cancellationToken);
                throw new InvalidOperationException("Exam sitting has expired and was automatically submitted.");
            }

            int remainingSec = Math.Max(0, (int)(existingSitting.ServerDeadlineUtc - nowUtc).TotalSeconds);
            var activeQuestions = exam.Questions.OrderBy(q => q.QuestionNumber).Select(q => new ExamQuestionDto(
                q.Id,
                q.QuestionNumber,
                q.QuestionTextHtml,
                q.QuestionType,
                q.Points,
                q.Options.OrderBy(o => o.DisplayOrder).Select(o => new ExamQuestionOptionDto(o.Id, o.OptionTextHtml, o.DisplayOrder)).ToList(),
                existingSitting.Answers.Where(a => a.QuestionId == q.Id)
                    .Select(a => a.SelectedOptionId != null ? a.SelectedOptionId.Value.ToString() : a.StudentResponseText)
                    .FirstOrDefault())).ToList();

            return new ExamSittingDto(
                existingSitting.Id,
                exam.Id,
                exam.Title,
                exam.CourseSection.Course.Code,
                exam.DurationMinutes,
                existingSitting.StartedAtUtc,
                existingSitting.ServerDeadlineUtc,
                remainingSec,
                activeQuestions);
        }

        if (nowUtc < exam.StartWindowUtc)
            throw new InvalidOperationException($"This exam opens on {exam.StartWindowUtc:yyyy-MM-dd HH:mm} UTC.");
        if (nowUtc > exam.EndWindowUtc)
            throw new InvalidOperationException("The exam window has closed.");

        // The sitting can never run past the end of the window.
        int allowedMinutes = (int)Math.Max(1, Math.Min(exam.DurationMinutes, Math.Floor((exam.EndWindowUtc - nowUtc).TotalMinutes)));
        var sitting = new ExamSitting(request.ExamId, request.StudentId, allowedMinutes, nowUtc);
        _dbContext.ExamSittings.Add(sitting);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var questions = exam.RandomizeQuestions
            ? exam.Questions.OrderBy(_ => Random.Shared.Next()).ToList()
            : exam.Questions.OrderBy(q => q.QuestionNumber).ToList();

        var questionDtos = questions.Select((q, idx) => new ExamQuestionDto(
            q.Id,
            idx + 1,
            q.QuestionTextHtml,
            q.QuestionType,
            q.Points,
            q.Options.OrderBy(o => o.DisplayOrder).Select(o => new ExamQuestionOptionDto(o.Id, o.OptionTextHtml, o.DisplayOrder)).ToList(),
            null)).ToList();

        return new ExamSittingDto(
            sitting.Id,
            exam.Id,
            exam.Title,
            exam.CourseSection.Course.Code,
            exam.DurationMinutes,
            sitting.StartedAtUtc,
            sitting.ServerDeadlineUtc,
            allowedMinutes * 60,
            questionDtos);
    }

    public async Task<bool> Handle(SubmitExamAnswerCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var sitting = await _dbContext.ExamSittings
            .FirstOrDefaultAsync(s => s.Id == request.ExamSittingId && s.StudentId == request.StudentId, cancellationToken);

        if (sitting == null)
            throw new KeyNotFoundException("Exam sitting not found.");

        if (sitting.Status != ExamSittingStatus.InProgress)
            throw new InvalidOperationException("Cannot submit answer: Exam sitting is no longer active.");

        DateTime nowUtc = DateTime.UtcNow;
        if (sitting.IsExpired(nowUtc))
        {
            await AutoSubmitExpiredAsync(sitting.Id, cancellationToken);
            throw new ExamTimeExpiredException(sitting.Id, sitting.ServerDeadlineUtc);
        }

        var question = await _dbContext.ExamQuestions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == request.QuestionId && q.ExamId == sitting.ExamId, cancellationToken);
        if (question == null)
            throw new InvalidOperationException("That question does not belong to this exam.");
        if (request.SelectedOptionId.HasValue && question.Options.All(o => o.Id != request.SelectedOptionId.Value))
            throw new InvalidOperationException("That option does not belong to this question.");

        var existingAnswer = await _dbContext.ExamAnswers
            .FirstOrDefaultAsync(a => a.ExamSittingId == sitting.Id && a.QuestionId == request.QuestionId, cancellationToken);

        if (existingAnswer != null)
        {
            _dbContext.ExamAnswers.Remove(existingAnswer);
        }

        var answer = new ExamAnswer(sitting.Id, request.QuestionId, request.SelectedOptionId, request.AnswerText);
        _dbContext.ExamAnswers.Add(answer);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<decimal> Handle(FinishExamSittingCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var sitting = await _dbContext.ExamSittings
            .Include(s => s.Exam)
                .ThenInclude(e => e.Questions)
                    .ThenInclude(q => q.Options)
            .Include(s => s.Answers)
            .FirstOrDefaultAsync(s => s.Id == request.ExamSittingId && s.StudentId == request.StudentId, cancellationToken);

        if (sitting == null)
            throw new KeyNotFoundException("Exam sitting not found.");

        if (sitting.Status != ExamSittingStatus.InProgress)
            return sitting.TotalScoreEarned;

        decimal totalScore = ScoreObjectiveAnswers(sitting);
        sitting.Submit(DateTime.UtcNow, isAutoSubmitted: false);
        sitting.UpdateScore(totalScore);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return totalScore;
    }

    /// <summary>Auto-submits a sitting whose time ran out, scoring whatever was answered (never leaves it at zero).</summary>
    private async Task AutoSubmitExpiredAsync(Guid sittingId, CancellationToken ct)
    {
        var sitting = await _dbContext.ExamSittings
            .Include(s => s.Exam).ThenInclude(e => e.Questions).ThenInclude(q => q.Options)
            .Include(s => s.Answers)
            .FirstAsync(s => s.Id == sittingId, ct);
        if (sitting.Status != ExamSittingStatus.InProgress) return;
        decimal total = ScoreObjectiveAnswers(sitting);
        sitting.Submit(DateTime.UtcNow, isAutoSubmitted: true);
        sitting.UpdateScore(total);
        await _dbContext.SaveChangesAsync(ct);
    }

    /// <summary>Scores multiple-choice and true/false answers. Written answers stay at zero until the instructor grades them.</summary>
    private static decimal ScoreObjectiveAnswers(ExamSitting sitting)
    {
        decimal totalScore = 0m;
        foreach (var q in sitting.Exam.Questions)
        {
            var answer = sitting.Answers.FirstOrDefault(a => a.QuestionId == q.Id);
            if (answer == null) continue;
            if (q.QuestionType != QuestionType.MultipleChoice && q.QuestionType != QuestionType.TrueFalse) continue;

            var correctOption = q.Options.FirstOrDefault(o => o.IsCorrect);
            if (correctOption != null && answer.SelectedOptionId == correctOption.Id)
            {
                answer.AwardPoints(q.Points, null, "Auto-graded: correct.");
                totalScore += q.Points;
            }
            else
            {
                answer.AwardPoints(0m, null, "Auto-graded: incorrect.");
            }
        }
        return totalScore;
    }

    public async Task<Guid> Handle(UploadDepositSlipCommand request, CancellationToken cancellationToken)
    {
        EnsureStudentOwnership(request.StudentId);

        var student = await _dbContext.Students
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException("Student record not found.");

        var finAccount = await _dbContext.FinancialAccounts
            .FirstOrDefaultAsync(fa => fa.StudentId == student.Id, cancellationToken);

        if (finAccount == null)
        {
            finAccount = new FinancialAccount(student.Id, student.StudentIdNumber);
            _dbContext.FinancialAccounts.Add(finAccount);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        string refNumber = "PAY-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string serialNumber = "REC-" + DateTime.UtcNow.ToString("yyyy") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var payment = new StudentPayment(
            finAccount.Id,
            student.Id,
            refNumber,
            serialNumber,
            new Money(request.Amount, request.Currency),
            PaymentMethod.BankTransfer,
            null,
            null,
            request.DepositSlipUrl,
            request.BankReferenceNumber);

        _dbContext.StudentPayments.Add(payment);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return payment.Id;
    }
}
