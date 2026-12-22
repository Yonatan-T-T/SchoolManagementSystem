using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Attendance;

public record AttendanceRosterEntryDto(Guid StudentId, string StudentIdNumber, string StudentName, AttendanceStatus? Status, string? Note);
public record AttendanceSheetDto(Guid CourseSectionId, string CourseCode, string SectionNumber, DateOnly Date, bool IsScheduledDay, List<AttendanceRosterEntryDto> Roster);
public record AttendanceMarkDto(Guid StudentId, AttendanceStatus Status, string? Note);

public record StudentAttendanceSummaryDto(
    Guid CourseSectionId, string CourseCode, string CourseTitle,
    int SessionsRecorded, int Present, int Late, int Absent, int Excused, double AttendancePercentage);

public record GetAttendanceSheetQuery(Guid InstructorUserId, Guid CourseSectionId, DateOnly Date) : IRequest<AttendanceSheetDto>;
public record SaveAttendanceCommand(Guid InstructorUserId, Guid CourseSectionId, DateOnly Date, List<AttendanceMarkDto> Marks) : IRequest<int>;
public record GetStudentAttendanceQuery(Guid StudentId) : IRequest<List<StudentAttendanceSummaryDto>>;

public class SaveAttendanceValidator : AbstractValidator<SaveAttendanceCommand>
{
    public SaveAttendanceValidator()
    {
        RuleFor(x => x.Marks).NotEmpty().Must(m => m.Select(x => x.StudentId).Distinct().Count() == m.Count).WithMessage("Each student may appear once.");
        RuleForEach(x => x.Marks).ChildRules(m => m.RuleFor(x => x.Note).MaximumLength(500));
        RuleFor(x => x.Date).Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))).WithMessage("Attendance cannot be recorded for a future date.");
    }
}

public class AttendanceHandlers :
    IRequestHandler<GetAttendanceSheetQuery, AttendanceSheetDto>,
    IRequestHandler<SaveAttendanceCommand, int>,
    IRequestHandler<GetStudentAttendanceQuery, List<StudentAttendanceSummaryDto>>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;
    private readonly ICurrentUserService _current;
    private readonly IInstitutionSettingsProvider _institution;

    public AttendanceHandlers(ISMSDbContext db, INotifier notifier, ICurrentUserService current, IInstitutionSettingsProvider institution)
    {
        _db = db;
        _notifier = notifier;
        _current = current;
        _institution = institution;
    }

    /// <summary>Only the section's own instructor (or a SuperAdmin) takes its attendance.</summary>
    private async Task<CourseSection> LoadOwnedSection(Guid instructorUserId, Guid sectionId, CancellationToken ct)
    {
        var section = await _db.CourseSections.Include(s => s.Course).FirstOrDefaultAsync(s => s.Id == sectionId, ct)
                      ?? throw new KeyNotFoundException("Course section not found.");
        if (section.InstructorId != instructorUserId && !_current.IsInRole(nameof(UserRoleType.SuperAdmin)))
            throw new ForbiddenAccessException("You are not the instructor of this section.");
        return section;
    }

    private static bool IsScheduled(CourseSection s, DateOnly d) =>
        (s.ScheduleDays & (ScheduleDays)(1 << (((int)d.DayOfWeek + 6) % 7))) != ScheduleDays.None;

    private IQueryable<Domain.Entities.Students.Enrollment> ActiveRoster(Guid sectionId) =>
        _db.Enrollments.Where(e => e.CourseSectionId == sectionId && e.Status == EnrollmentStatus.Enrolled);

    public async Task<AttendanceSheetDto> Handle(GetAttendanceSheetQuery request, CancellationToken ct)
    {
        var section = await LoadOwnedSection(request.InstructorUserId, request.CourseSectionId, ct);
        var marks = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.CourseSectionId == section.Id && a.SessionDate == request.Date).ToDictionaryAsync(a => a.StudentId, ct);
        var students = await ActiveRoster(section.Id).AsNoTracking()
            .Select(e => new { e.StudentId, e.Student.StudentIdNumber, e.Student.User.FirstName, e.Student.User.LastName })
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToListAsync(ct);

        var roster = students.Select(s => new AttendanceRosterEntryDto(
            s.StudentId, s.StudentIdNumber, $"{s.FirstName} {s.LastName}".Trim(),
            marks.TryGetValue(s.StudentId, out var m) ? m.Status : null,
            marks.TryGetValue(s.StudentId, out var m2) ? m2.Note : null)).ToList();
        return new AttendanceSheetDto(section.Id, section.Course.Code, section.SectionNumber, request.Date, IsScheduled(section, request.Date), roster);
    }

    public async Task<int> Handle(SaveAttendanceCommand request, CancellationToken ct)
    {
        var section = await LoadOwnedSection(request.InstructorUserId, request.CourseSectionId, ct);
        var enrolled = await ActiveRoster(section.Id).Select(e => e.StudentId).ToListAsync(ct);
        var stranger = request.Marks.FirstOrDefault(m => !enrolled.Contains(m.StudentId));
        if (stranger != null) throw new InvalidOperationException("A student in this request is not enrolled in the section.");

        var existing = await _db.AttendanceRecords
            .Where(a => a.CourseSectionId == section.Id && a.SessionDate == request.Date).ToDictionaryAsync(a => a.StudentId, ct);
        var studentUsers = await _db.Students.Where(s => enrolled.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.UserId, ct);
        // In a school, guardians are told of absences too; a university keeps student records to the student.
        bool school = (await _institution.GetAsync(ct)).Mode == InstitutionMode.K12;
        var markedIds = request.Marks.Select(m => m.StudentId).ToList();
        var guardians = school
            ? await _db.GuardianLinks.Where(l => markedIds.Contains(l.StudentId) && l.IsActive).Select(l => new { l.StudentId, l.GuardianUserId }).ToListAsync(ct)
            : new();
        var firstNames = school
            ? await _db.Students.Where(s => markedIds.Contains(s.Id)).Select(s => new { s.Id, s.User.FirstName }).ToDictionaryAsync(s => s.Id, s => s.FirstName, ct)
            : new();

        foreach (var m in request.Marks)
        {
            bool newlyAbsent;
            if (existing.TryGetValue(m.StudentId, out var rec))
            {
                newlyAbsent = m.Status == AttendanceStatus.Absent && rec.Status != AttendanceStatus.Absent;
                rec.Update(m.Status, m.Note, request.InstructorUserId);
            }
            else
            {
                newlyAbsent = m.Status == AttendanceStatus.Absent;
                _db.AttendanceRecords.Add(new AttendanceRecord(section.Id, m.StudentId, request.Date, m.Status, m.Note, request.InstructorUserId));
            }
            if (!newlyAbsent) continue;
            if (!school)
            {
                _notifier.Notify(studentUsers[m.StudentId], "Marked absent",
                    $"You were marked absent in {section.Course.Code} on {request.Date:d MMM yyyy}. If this is a mistake, speak to your instructor.");
                continue;
            }
            _notifier.Notify(studentUsers[m.StudentId], "Marked absent",
                $"You were marked absent from {section.Course.Title} on {request.Date:d MMM yyyy}. If this is a mistake, speak to your teacher.");
            foreach (var g in guardians.Where(g => g.StudentId == m.StudentId))
                _notifier.Notify(g.GuardianUserId, "Absent from a lesson",
                    $"{firstNames.GetValueOrDefault(m.StudentId)} was marked absent from {section.Course.Title} on {request.Date:d MMM yyyy}. If this is a mistake, please contact the school.");
        }

        await _db.SaveChangesAsync(ct);
        return request.Marks.Count;
    }

    public async Task<List<StudentAttendanceSummaryDto>> Handle(GetStudentAttendanceQuery request, CancellationToken ct)
    {
        var schoolSemester = await SMS.Application.Features.Classes.ClassRules.SchoolListingSemesterAsync(_db, _institution, ct);
        var sections = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == request.StudentId && e.Status == EnrollmentStatus.Enrolled)
            .Where(e => schoolSemester == null || e.CourseSection.SemesterId == schoolSemester)
            .Select(e => new { e.CourseSectionId, e.CourseSection.Course.Code, e.CourseSection.Course.Title })
            .ToListAsync(ct);
        var ids = sections.Select(s => s.CourseSectionId).ToList();
        var marks = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.StudentId == request.StudentId && ids.Contains(a.CourseSectionId)).ToListAsync(ct);

        return sections.Select(s =>
        {
            var m = marks.Where(a => a.CourseSectionId == s.CourseSectionId).ToList();
            int present = m.Count(a => a.Status == AttendanceStatus.Present), late = m.Count(a => a.Status == AttendanceStatus.Late);
            int absent = m.Count(a => a.Status == AttendanceStatus.Absent), excused = m.Count(a => a.Status == AttendanceStatus.Excused);
            // Excused sessions do not count against the student; late counts as attended.
            int counted = m.Count - excused;
            double pct = counted == 0 ? 100 : Math.Round(100.0 * (present + late) / counted, 1);
            return new StudentAttendanceSummaryDto(s.CourseSectionId, s.Code, s.Title, m.Count, present, late, absent, excused, pct);
        }).OrderBy(s => s.CourseCode).ToList();
    }
}
