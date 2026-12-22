using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.RegistrarPortal.Handlers;

public class RegistrarCommandHandlers :
    IRequestHandler<AdmitStudentCommand, StudentSummaryDto>,
    IRequestHandler<SetAcademicStandingCommand, bool>,
    IRequestHandler<ApplyAcademicHoldCommand, Guid>,
    IRequestHandler<ReleaseAcademicHoldCommand, bool>,
    IRequestHandler<ConfigureAcademicCalendarCommand, Guid>,
    IRequestHandler<CreateCourseCommand, Guid>,
    IRequestHandler<ConfigureCoursePrerequisiteCommand, bool>,
    IRequestHandler<CreateCourseSectionCommand, Guid>,
    IRequestHandler<ReviewGradeChangeRequestCommand, bool>,
    IRequestHandler<PublishSemesterGradesCommand, int>
{
    private readonly ISMSDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;

    private readonly SMS.Application.Features.Notifications.INotifier _notifier;

    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;

    public RegistrarCommandHandlers(
        ISMSDbContext dbContext,
        IPasswordHasher passwordHasher,
        SMS.Application.Features.Notifications.INotifier notifier,
        SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _institution = institution;
        _notifier = notifier;
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    public async Task<StudentSummaryDto> Handle(AdmitStudentCommand request, CancellationToken cancellationToken)
    {
        string? email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        bool school = _institution != null && (await _institution.GetAsync(cancellationToken)).Mode == InstitutionMode.K12;
        if (!school && (email == null || string.IsNullOrEmpty(request.InitialPassword)))
            throw new SMS.Application.Common.Exceptions.ValidationException(new[]
            {
                new FluentValidation.Results.ValidationFailure(email == null ? nameof(request.Email) : nameof(request.InitialPassword),
                    email == null ? "Email is required." : "Initial password is required."),
            });

        if (email != null && await _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken))
            throw new InvalidOperationException($"A user with email '{email}' already exists.");

        var program = await _dbContext.Programs
            .Include(p => p.Department)
            .FirstOrDefaultAsync(p => p.Id == request.ProgramId, cancellationToken);

        if (program == null)
            throw new KeyNotFoundException("Degree program not found.");

        // A pupil admitted without a password gets one that nobody knows; the school prints a sign-in slip when they need one.
        string passwordHash = _passwordHasher.HashPassword(string.IsNullOrEmpty(request.InitialPassword)
            ? Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48))
            : request.InitialPassword);
        var user = new User(email, passwordHash, request.FirstName, request.LastName, request.PhoneNumber, request.NationalId);
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Assign Student role
        var studentRole = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == "Student", cancellationToken);
        if (studentRole != null)
        {
            _dbContext.UserRoles.Add(new UserRole(user.Id, studentRole.Id));
        }

        // Generate Student ID Number
        int studentCount = await _dbContext.Students.CountAsync(cancellationToken) + 1;
        string studentIdNumber = $"STU-{request.AdmissionDate.Year}-{studentCount:D4}";

        var student = new Student(
            user.Id,
            studentIdNumber,
            request.ProgramId,
            request.AdmissionDate,
            request.CurrentSemesterId);

        _dbContext.Students.Add(student);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Initialize Financial Account
        string accNumber = $"ACC-{studentIdNumber}";
        var finAccount = new FinancialAccount(student.Id, accNumber);
        _dbContext.FinancialAccounts.Add(finAccount);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new StudentSummaryDto(
            student.Id,
            user.Id,
            student.StudentIdNumber,
            user.FullName,
            user.Email,
            program.Name,
            program.Department.Name,
            student.AcademicStanding,
            student.CumulativeGpa,
            student.TotalCreditsEarned,
            student.HasActiveFinancialHold,
            student.HasActiveAcademicHold,
            student.AdmissionDate);
    }

    public async Task<bool> Handle(SetAcademicStandingCommand request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students.FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);
        if (student == null)
            throw new KeyNotFoundException("Student record not found.");

        student.SetAcademicStanding(request.Standing);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<Guid> Handle(ApplyAcademicHoldCommand request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students.FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);
        if (student == null)
            throw new KeyNotFoundException("Student not found.");

        var hold = new AcademicHold(student.Id, request.Reason, request.PlacedByUserId);
        _dbContext.AcademicHolds.Add(hold);

        student.SetAcademicHold(true);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return hold.Id;
    }

    public async Task<bool> Handle(ReleaseAcademicHoldCommand request, CancellationToken cancellationToken)
    {
        var hold = await _dbContext.AcademicHolds
            .Include(h => h.Student)
            .FirstOrDefaultAsync(h => h.Id == request.HoldId, cancellationToken);

        if (hold == null)
            throw new KeyNotFoundException("Academic hold not found.");

        hold.Resolve(request.ResolvedByUserId);

        bool otherHoldsExist = await _dbContext.AcademicHolds
            .AnyAsync(h => h.StudentId == hold.StudentId && h.Id != hold.Id && h.IsActive, cancellationToken);

        if (!otherHoldsExist)
        {
            hold.Student.SetAcademicHold(false);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<Guid> Handle(ConfigureAcademicCalendarCommand request, CancellationToken cancellationToken)
    {
        var academicYear = new AcademicCalendarYear(
            request.AcademicYearName,
            request.YearStartDate,
            request.YearEndDate,
            isActive: true);

        _dbContext.AcademicCalendarYears.Add(academicYear);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var semester = new Semester(
            academicYear.Id,
            request.SemesterName,
            request.Term,
            request.SemesterStartDate,
            request.SemesterEndDate,
            request.RegistrationStartDateUtc,
            request.RegistrationEndDateUtc,
            request.AddDropDeadlineUtc,
            request.GradeSubmissionDeadlineUtc,
            isCurrent: true);

        _dbContext.Semesters.Add(semester);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return semester.Id;
    }

    public async Task<Guid> Handle(CreateCourseCommand request, CancellationToken cancellationToken)
    {
        var course = new Course(
            request.DepartmentId,
            request.Code,
            request.Title,
            request.Description,
            request.Credits,
            request.LectureHours,
            request.LabHours,
            request.HasLabFee);

        _dbContext.Courses.Add(course);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return course.Id;
    }

    public async Task<bool> Handle(ConfigureCoursePrerequisiteCommand request, CancellationToken cancellationToken)
    {
        var prerequisite = new CoursePrerequisite(
            request.CourseId,
            request.PrerequisiteCourseId,
            request.MinimumGrade,
            request.Type);

        _dbContext.CoursePrerequisites.Add(prerequisite);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<Guid> Handle(CreateCourseSectionCommand request, CancellationToken cancellationToken)
    {
        // A room or an instructor cannot be in two places at once.
        var sameTerm = await _dbContext.CourseSections.Include(cs => cs.Course)
            .Where(cs => cs.SemesterId == request.SemesterId).ToListAsync(cancellationToken);
        bool realRoom = !string.IsNullOrWhiteSpace(request.RoomNumber) && !request.RoomNumber.Trim().Equals("TBA", StringComparison.OrdinalIgnoreCase);
        var roomClash = realRoom ? sameTerm.FirstOrDefault(cs =>
            cs.RoomNumber.Trim().Equals(request.RoomNumber.Trim(), StringComparison.OrdinalIgnoreCase) &&
            cs.HasTimeConflictWith(request.ScheduleDays, request.StartTime, request.EndTime)) : null;
        if (roomClash != null)
            throw new InvalidOperationException($"Room Conflict: {roomClash.RoomNumber} is already used by {roomClash.Course.Code}-{roomClash.SectionNumber} at an overlapping time.");
        var teacherClash = request.InstructorId.HasValue ? sameTerm.FirstOrDefault(cs =>
            cs.InstructorId == request.InstructorId &&
            cs.HasTimeConflictWith(request.ScheduleDays, request.StartTime, request.EndTime)) : null;
        if (teacherClash != null)
            throw new InvalidOperationException($"Schedule Conflict: this instructor already teaches {teacherClash.Course.Code}-{teacherClash.SectionNumber} at an overlapping time.");

        var section = new CourseSection(
            request.CourseId,
            request.SemesterId,
            request.SectionNumber,
            request.RoomNumber,
            request.ScheduleDays,
            request.StartTime,
            request.EndTime,
            request.MaxCapacity,
            request.InstructorId);

        _dbContext.CourseSections.Add(section);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return section.Id;
    }

    public async Task<bool> Handle(ReviewGradeChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var gcr = await _dbContext.GradeChangeRequests
            .Include(r => r.GradeRecord)
            .FirstOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken);

        if (gcr == null)
            throw new KeyNotFoundException("Grade change request not found.");

        if (gcr.Status != ApprovalStatus.Pending)
            throw new InvalidOperationException($"Request is already {gcr.Status}.");

        if (request.Approved)
        {
            gcr.Approve(request.ReviewerUserId, request.ReviewerNotes);
            if (gcr.ProposedMarksJson != null)
            {
                // K-12: the proposed assessment marks replace the old ones. Schools have no GPA or standing to recompute; an approved
                // semester result (average and ranks) follows the corrected mark.
                await SMS.Application.Features.SchoolResults.SchoolMarkRules.ApplyMarkChangeAsync(_dbContext, gcr.GradeRecord, gcr.ProposedMarksJson, request.ReviewerUserId, cancellationToken);
                _notifier.Notify(gcr.TeacherId, "Mark change approved", $"Your mark change ({gcr.OldGrade} to {gcr.NewGrade}) was approved.");
                await _dbContext.SaveChangesAsync(cancellationToken);
                return true;
            }
            // Apply exactly what the teacher proposed. (Requests filed before the split was stored fall back to a 40/60 split.)
            decimal continuousScore = gcr.NewContinuousScore + gcr.NewExamScore > 0 ? gcr.NewContinuousScore : Math.Round(gcr.NewScore * 0.4m, 2);
            decimal examScore = gcr.NewContinuousScore + gcr.NewExamScore > 0 ? gcr.NewExamScore : Math.Round(gcr.NewScore - continuousScore, 2);
            gcr.GradeRecord.ApplyGradeCorrection(continuousScore, examScore);
            // The correction changes a posted grade, so the student's GPA, credits and standing must follow.
            if (gcr.GradeRecord.ApprovedByRegistrarAtUtc != null)
            {
                await SMS.Application.Features.Grades.GradePosting.CompleteEnrollmentAsync(_dbContext, gcr.GradeRecord.EnrollmentId, cancellationToken);
                await SMS.Application.Features.Grades.GradePosting.RecalculateStudentAsync(_dbContext, gcr.GradeRecord.StudentId, null, cancellationToken);
            }
        }
        else
        {
            gcr.Reject(request.ReviewerUserId, request.ReviewerNotes ?? "Rejected by Registrar.");
        }

        _notifier.Notify(gcr.TeacherId,
            request.Approved ? "Grade change approved" : "Grade change rejected",
            request.Approved
                ? $"Your grade change request ({gcr.OldGrade} to {gcr.NewGrade}) was approved."
                : $"Your grade change request was rejected: {request.ReviewerNotes ?? "no reason given"}.");

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> Handle(PublishSemesterGradesCommand request, CancellationToken cancellationToken)
    {
        var grades = await _dbContext.GradeRecords
            .Include(gr => gr.CourseSection)
            .Where(gr => gr.CourseSection.SemesterId == request.SemesterId && gr.IsLocked && gr.ApprovedByRegistrarAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var gr in grades)
        {
            gr.ApproveByRegistrar();
        }
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Posting makes the grades official: enrollments complete (or fail), and each student's GPA, credits and standing are recomputed.
        await SMS.Application.Features.Grades.GradePosting.PostAsync(_dbContext, _notifier, grades, request.SemesterId, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return grades.Count;
    }
}
