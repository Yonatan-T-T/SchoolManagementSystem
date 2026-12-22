using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Classes;

// K-12 phase B: school years, each grade's subjects, classes with homeroom teachers, placing pupils in classes and the
// daily register. Every request here is refused in a university install (InstitutionFeature.Classes).

// ---------- DTOs ----------

public record SchoolSemesterDto(Guid Id, string Name, SemesterTerm Term, DateOnly StartDate, DateOnly EndDate, bool IsCurrent);
public record SchoolYearDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, bool IsActive, List<SchoolSemesterDto> Semesters);

public record GradeSubjectDto(Guid Id, Guid CourseId, string Code, string Title, int PeriodsPerWeek);
public record GradeLevelDto(Guid ProgramId, int GradeOrder, string Code, string Name, SchoolStage Stage, int PupilCount, int ClassCount, List<GradeSubjectDto> Subjects);

public record ClassGroupSummaryDto(
    Guid Id, Guid YearId, string YearName, Guid ProgramId, int GradeOrder, string GradeName, string Name, string DisplayName,
    string SectionCode, Guid? HomeroomTeacherUserId, string? HomeroomTeacherName, string RoomNumber, int Capacity, int PupilCount);
public record ClassPupilDto(Guid StudentId, string StudentIdNumber, string Name, DateOnly JoinedOn);
public record SubjectClassDto(
    Guid CourseId, string Code, string Title, int PeriodsPerWeek, Guid? TeacherUserId, string? TeacherName,
    ScheduleDays ScheduleDays, TimeOnly StartTime, TimeOnly EndTime, bool IsTimetabled, List<Guid> SectionIds);
public record ClassGroupDetailDto(ClassGroupSummaryDto Class, List<ClassPupilDto> Pupils, List<SubjectClassDto> Subjects);
public record UnplacedPupilDto(Guid StudentId, string StudentIdNumber, string Name);
public record TeacherLookupDto(Guid UserId, string Name, string? HomeroomOf);
public record PlacementResultDto(int Placed, int Moved, int AlreadyInClass);

public record DailyRegisterEntryDto(Guid StudentId, string StudentIdNumber, string Name, AttendanceStatus? Status, string? Note);
public record DailyRegisterDto(Guid ClassGroupId, string ClassName, DateOnly Date, bool IsWeekend, bool CanEdit, List<DailyRegisterEntryDto> Pupils);
public record DailyMarkDto(Guid StudentId, AttendanceStatus Status, string? Note);
public record HomeroomClassDto(Guid Id, string DisplayName, string YearName, string RoomNumber, int PupilCount, bool TakenToday);

public record PupilAttendanceSummaryDto(int DaysRecorded, int Present, int Late, int Absent, int Excused, double AttendancePercentage, List<DateOnly> RecentAbsences);
public record PupilClassDto(Guid ClassGroupId, string DisplayName, string GradeName, string YearName, string RoomNumber, string? HomeroomTeacherName, PupilAttendanceSummaryDto Attendance);
public record PupilClassStatusDto(bool IsPlaced, PupilClassDto? Class);

// ---------- Requests ----------

[RequiresFeature(InstitutionFeature.Classes)]
public record GetSchoolYearsQuery : IRequest<List<SchoolYearDto>>;

/// <summary>A school year with its two semesters. With MakeCurrent, the semester running today (or else the first) becomes current.</summary>
[RequiresFeature(InstitutionFeature.Classes)]
public record SetUpSchoolYearCommand(
    string Name, DateOnly FirstSemesterStart, DateOnly FirstSemesterEnd, DateOnly SecondSemesterStart, DateOnly SecondSemesterEnd,
    bool MakeCurrent) : IRequest<Guid>;

[RequiresFeature(InstitutionFeature.Classes)]
public record SetCurrentSemesterCommand(Guid SemesterId) : IRequest<bool>;

/// <summary>Creates the grades the school teaches (for example KG 1 to Grade 8). Existing grades are kept.</summary>
[RequiresFeature(InstitutionFeature.Classes)]
public record SetUpGradesCommand(int LowestGrade, int HighestGrade) : IRequest<int>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetGradeLevelsQuery : IRequest<List<GradeLevelDto>>;

/// <summary>Adds a subject to a grade. Code is short ("MATH"); the subject's full code becomes "G07-MATH".</summary>
[RequiresFeature(InstitutionFeature.Classes)]
public record AddGradeSubjectCommand(Guid ProgramId, string Code, string Title, int PeriodsPerWeek) : IRequest<GradeSubjectDto>;

[RequiresFeature(InstitutionFeature.Classes)]
public record UpdateGradeSubjectCommand(Guid GradeSubjectId, string Title, int PeriodsPerWeek) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.Classes)]
public record RemoveGradeSubjectCommand(Guid GradeSubjectId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetClassGroupsQuery(Guid? YearId = null) : IRequest<List<ClassGroupSummaryDto>>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetClassGroupQuery(Guid ClassGroupId) : IRequest<ClassGroupDetailDto>;

[RequiresFeature(InstitutionFeature.Classes)]
public record CreateClassGroupCommand(Guid YearId, Guid ProgramId, string Name, string RoomNumber, int Capacity, Guid? HomeroomTeacherUserId) : IRequest<Guid>;

[RequiresFeature(InstitutionFeature.Classes)]
public record UpdateClassGroupCommand(Guid ClassGroupId, string RoomNumber, int Capacity, Guid? HomeroomTeacherUserId) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.Classes)]
public record DeleteClassGroupCommand(Guid ClassGroupId) : IRequest<bool>;

/// <summary>Sets who teaches a subject to a class, and when, for every semester of the year that has not ended.</summary>
[RequiresFeature(InstitutionFeature.Classes)]
public record UpdateSubjectClassCommand(Guid ClassGroupId, Guid CourseId, Guid? TeacherUserId, ScheduleDays ScheduleDays, TimeOnly StartTime, TimeOnly EndTime) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetUnplacedPupilsQuery(Guid ClassGroupId) : IRequest<List<UnplacedPupilDto>>;

/// <summary>Places pupils in a class. A pupil already in another class of the same year is moved, with their marks.</summary>
[RequiresFeature(InstitutionFeature.Classes)]
public record PlacePupilsCommand(Guid ClassGroupId, List<Guid> StudentIds) : IRequest<PlacementResultDto>;

[RequiresFeature(InstitutionFeature.Classes)]
public record RemovePupilFromClassCommand(Guid ClassGroupId, Guid StudentId, string Reason) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetTeacherLookupQuery : IRequest<List<TeacherLookupDto>>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetHomeroomClassesQuery : IRequest<List<HomeroomClassDto>>;

[RequiresFeature(InstitutionFeature.Classes)]
public record GetDailyRegisterQuery(Guid ClassGroupId, DateOnly Date) : IRequest<DailyRegisterDto>;

[RequiresFeature(InstitutionFeature.Classes)]
public record SaveDailyRegisterCommand(Guid ClassGroupId, DateOnly Date, List<DailyMarkDto> Marks) : IRequest<int>;

/// <summary>A pupil's class this year and their daily-register totals. Access is checked by the caller (pupil or linked guardian).</summary>
[RequiresFeature(InstitutionFeature.Classes)]
public record GetPupilClassQuery(Guid StudentId) : IRequest<PupilClassStatusDto>;

// ---------- Validators ----------

public class SetUpSchoolYearValidator : AbstractValidator<SetUpSchoolYearCommand>
{
    public SetUpSchoolYearValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.FirstSemesterEnd).GreaterThan(x => x.FirstSemesterStart).WithMessage("The first semester must end after it starts.");
        RuleFor(x => x.SecondSemesterStart).GreaterThan(x => x.FirstSemesterEnd).WithMessage("The second semester must start after the first one ends.");
        RuleFor(x => x.SecondSemesterEnd).GreaterThan(x => x.SecondSemesterStart).WithMessage("The second semester must end after it starts.");
        RuleFor(x => x).Must(x => x.SecondSemesterEnd.DayNumber - x.FirstSemesterStart.DayNumber <= 400)
            .WithMessage("A school year cannot be longer than about 13 months.");
    }
}

public class SetUpGradesValidator : AbstractValidator<SetUpGradesCommand>
{
    public SetUpGradesValidator()
    {
        RuleFor(x => x.LowestGrade).InclusiveBetween(-2, 12);
        RuleFor(x => x.HighestGrade).InclusiveBetween(-2, 12);
        RuleFor(x => x).Must(x => x.LowestGrade <= x.HighestGrade).WithMessage("The lowest grade must not be above the highest grade.");
    }
}

public class AddGradeSubjectValidator : AbstractValidator<AddGradeSubjectCommand>
{
    public AddGradeSubjectValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Matches("^[A-Za-z0-9]{2,8}$").WithMessage("The subject code is 2 to 8 letters or digits, for example MATH.");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.PeriodsPerWeek).InclusiveBetween(GradeSubject.MinPeriods, GradeSubject.MaxPeriods);
    }
}

public class UpdateGradeSubjectValidator : AbstractValidator<UpdateGradeSubjectCommand>
{
    public UpdateGradeSubjectValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.PeriodsPerWeek).InclusiveBetween(GradeSubject.MinPeriods, GradeSubject.MaxPeriods);
    }
}

public class CreateClassGroupValidator : AbstractValidator<CreateClassGroupCommand>
{
    public CreateClassGroupValidator()
    {
        RuleFor(x => x.Name).Must(ClassGroup.IsValidName).WithMessage("A class name is 1 to 6 letters or digits, for example \"A\" or \"B\".");
        RuleFor(x => x.RoomNumber).MaximumLength(50);
        RuleFor(x => x.Capacity).InclusiveBetween(ClassGroup.MinCapacity, ClassGroup.MaxCapacity);
    }
}

public class UpdateClassGroupValidator : AbstractValidator<UpdateClassGroupCommand>
{
    public UpdateClassGroupValidator()
    {
        RuleFor(x => x.RoomNumber).MaximumLength(50);
        RuleFor(x => x.Capacity).InclusiveBetween(ClassGroup.MinCapacity, ClassGroup.MaxCapacity);
    }
}

public class UpdateSubjectClassValidator : AbstractValidator<UpdateSubjectClassCommand>
{
    public UpdateSubjectClassValidator()
    {
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime).WithMessage("The period must end after it starts.");
        RuleFor(x => x.ScheduleDays).Must(d => ((int)d & ~0x7F) == 0).WithMessage("Unknown school day.");
    }
}

public class PlacePupilsValidator : AbstractValidator<PlacePupilsCommand>
{
    public PlacePupilsValidator()
    {
        RuleFor(x => x.StudentIds).NotEmpty().Must(ids => ids.Count <= 200).WithMessage("Place at most 200 pupils at a time.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Each pupil may appear once.");
    }
}

public class RemovePupilFromClassValidator : AbstractValidator<RemovePupilFromClassCommand>
{
    public RemovePupilFromClassValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
}

public class SaveDailyRegisterValidator : AbstractValidator<SaveDailyRegisterCommand>
{
    public SaveDailyRegisterValidator()
    {
        RuleFor(x => x.Marks).NotEmpty().Must(m => m.Select(x => x.StudentId).Distinct().Count() == m.Count).WithMessage("Each pupil may appear once.");
        RuleForEach(x => x.Marks).ChildRules(m =>
        {
            m.RuleFor(x => x.Note).MaximumLength(500);
            m.RuleFor(x => x.Status).IsInEnum();
        });
        RuleFor(x => x.Date).Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))).WithMessage("The register cannot be taken for a future date.");
    }
}

// ---------- Shared rules ----------

/// <summary>How classes, their subject classes and pupils' enrolments are kept in step.</summary>
public static class ClassRules
{
    /// <summary>Subject classes that have not been timetabled yet: no days, so they never clash with anything.</summary>
    public static readonly TimeOnly UnscheduledStart = new(8, 0);
    public static readonly TimeOnly UnscheduledEnd = new(8, 40);

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public static string DisplayName(string gradeName, string className) => $"{gradeName} {className}";

    /// <summary>Semesters of the year that have not ended: the ones pupils can still be placed in.</summary>
    public static Task<List<Semester>> OpenSemestersAsync(ISMSDbContext db, Guid yearId, CancellationToken ct)
    {
        var today = Today;
        return db.Semesters.Where(s => s.AcademicCalendarYearId == yearId && s.EndDate >= today).OrderBy(s => s.StartDate).ToListAsync(ct);
    }

    /// <summary>
    /// Makes sure the class has a subject class for every subject of its grade in every semester that has not ended.
    /// A new subject class copies the teacher and timetable of the same subject in another semester of the class, if any.
    /// Returns the class's subject classes in those semesters.
    /// </summary>
    public static async Task<List<CourseSection>> EnsureSubjectClassesAsync(ISMSDbContext db, ClassGroup cls, CancellationToken ct)
    {
        var semesters = await OpenSemestersAsync(db, cls.AcademicCalendarYearId, ct);
        var subjects = await db.GradeSubjects.Where(g => g.ProgramId == cls.ProgramId).ToListAsync(ct);
        if (semesters.Count == 0 || subjects.Count == 0) return new List<CourseSection>();

        var semesterIds = semesters.Select(s => s.Id).ToList();
        var courseIds = subjects.Select(s => s.CourseId).ToList();
        var existing = await db.CourseSections
            .Where(s => courseIds.Contains(s.CourseId) && semesterIds.Contains(s.SemesterId) && (s.ClassGroupId == cls.Id || s.SectionNumber == cls.SectionCode))
            .ToListAsync(ct);
        var otherTerms = await db.CourseSections.AsNoTracking().Where(s => s.ClassGroupId == cls.Id && courseIds.Contains(s.CourseId)).ToListAsync(ct);

        var result = new List<CourseSection>();
        foreach (var semester in semesters)
        foreach (var subject in subjects)
        {
            var section = existing.FirstOrDefault(s => s.CourseId == subject.CourseId && s.SemesterId == semester.Id && s.ClassGroupId == cls.Id)
                          ?? existing.FirstOrDefault(s => s.CourseId == subject.CourseId && s.SemesterId == semester.Id && s.ClassGroupId == null);
            if (section == null)
            {
                var template = otherTerms.FirstOrDefault(s => s.CourseId == subject.CourseId);
                section = template == null
                    ? new CourseSection(subject.CourseId, semester.Id, cls.SectionCode, cls.RoomNumber, ScheduleDays.None, UnscheduledStart, UnscheduledEnd, cls.Capacity)
                    : new CourseSection(subject.CourseId, semester.Id, cls.SectionCode, cls.RoomNumber, template.ScheduleDays, template.StartTime, template.EndTime, cls.Capacity, template.InstructorId);
                db.CourseSections.Add(section);
                existing.Add(section);
            }
            if (section.ClassGroupId != cls.Id) section.AttachToClass(cls.Id); // adopts a matching section made before classes existed
            result.Add(section);
        }
        await db.SaveChangesAsync(ct);
        return result;
    }

    /// <summary>
    /// Enrols the pupil in each subject class, writing what course registration writes: the enrolment, its grade record
    /// and the seat count. No tuition is posted (schools bill per month, not per course).
    /// </summary>
    public static async Task EnrolAsync(ISMSDbContext db, Guid studentId, IEnumerable<CourseSection> sections, CancellationToken ct)
    {
        var list = sections.ToList();
        var ids = list.Select(s => s.Id).ToList();
        var existing = await db.Enrollments.Where(e => e.StudentId == studentId && ids.Contains(e.CourseSectionId)).ToListAsync(ct);
        foreach (var section in list)
        {
            var enrollment = existing.FirstOrDefault(e => e.CourseSectionId == section.Id);
            if (enrollment is { Status: EnrollmentStatus.Enrolled }) continue;

            if (enrollment != null)
            {
                if (enrollment.Status is not (EnrollmentStatus.Dropped or EnrollmentStatus.Withdrawn)) continue; // completed: leave the record alone
                enrollment.Reactivate();
                if (!await db.GradeRecords.AnyAsync(g => g.EnrollmentId == enrollment.Id, ct))
                    db.GradeRecords.Add(new GradeRecord(enrollment.Id, studentId, section.Id));
            }
            else
            {
                enrollment = new Enrollment(studentId, section.Id, section.SemesterId);
                db.Enrollments.Add(enrollment);
                db.GradeRecords.Add(new GradeRecord(enrollment.Id, studentId, section.Id));
            }
            section.IncrementEnrollment();
        }
    }

    /// <summary>A subject class with any record attached cannot be deleted, so its class or subject cannot be removed.</summary>
    public static async Task<bool> SectionsInUseAsync(ISMSDbContext db, List<Guid> sectionIds, CancellationToken ct) =>
        sectionIds.Count > 0 && (
            await db.Enrollments.AnyAsync(e => sectionIds.Contains(e.CourseSectionId), ct) ||
            await db.Assignments.AnyAsync(a => sectionIds.Contains(a.CourseSectionId), ct) ||
            await db.Exams.AnyAsync(x => sectionIds.Contains(x.CourseSectionId), ct) ||
            await db.CourseModules.AnyAsync(m => sectionIds.Contains(m.CourseSectionId), ct) ||
            await db.CourseAnnouncements.AnyAsync(a => sectionIds.Contains(a.CourseSectionId), ct) ||
            await db.AttendanceRecords.AnyAsync(a => sectionIds.Contains(a.CourseSectionId), ct));

    /// <summary>The year of the current semester, or else the active year, or else the latest year.</summary>
    public static async Task<Guid?> CurrentYearIdAsync(ISMSDbContext db, CancellationToken ct) =>
        await db.Semesters.Where(s => s.IsCurrent).OrderByDescending(s => s.StartDate).Select(s => (Guid?)s.AcademicCalendarYearId).FirstOrDefaultAsync(ct)
        ?? await db.AcademicCalendarYears.Where(y => y.IsActive).OrderByDescending(y => y.StartDate).Select(y => (Guid?)y.Id).FirstOrDefaultAsync(ct)
        ?? await db.AcademicCalendarYears.OrderByDescending(y => y.StartDate).Select(y => (Guid?)y.Id).FirstOrDefaultAsync(ct);

    /// <summary>
    /// A K-12 pupil is enrolled in both semesters from placement, so lists of "my subjects" show the current semester only.
    /// Returns null for a university (lists unchanged) or when no semester is current.
    /// </summary>
    public static async Task<Guid?> SchoolListingSemesterAsync(ISMSDbContext db, IInstitutionSettingsProvider institution, CancellationToken ct) =>
        (await institution.GetAsync(ct)).Mode != InstitutionMode.K12
            ? null
            : await db.Semesters.Where(s => s.IsCurrent).OrderByDescending(s => s.StartDate).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);

    public static async Task EnsureTeacherAsync(ISMSDbContext db, Guid userId, CancellationToken ct)
    {
        bool isTeacher = await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.Role.RoleType == UserRoleType.Teacher && ur.User.IsActive, ct);
        if (!isTeacher) throw new InvalidOperationException("Only an active teacher can be given a class or a subject.");
    }
}

// ---------- School years and grades ----------

public class SchoolSetupHandlers :
    IRequestHandler<GetSchoolYearsQuery, List<SchoolYearDto>>,
    IRequestHandler<SetUpSchoolYearCommand, Guid>,
    IRequestHandler<SetCurrentSemesterCommand, bool>,
    IRequestHandler<SetUpGradesCommand, int>,
    IRequestHandler<GetGradeLevelsQuery, List<GradeLevelDto>>,
    IRequestHandler<AddGradeSubjectCommand, GradeSubjectDto>,
    IRequestHandler<UpdateGradeSubjectCommand, bool>,
    IRequestHandler<RemoveGradeSubjectCommand, bool>
{
    private readonly ISMSDbContext _db;
    public SchoolSetupHandlers(ISMSDbContext db) => _db = db;

    public async Task<List<SchoolYearDto>> Handle(GetSchoolYearsQuery request, CancellationToken ct)
    {
        var years = await _db.AcademicCalendarYears.AsNoTracking().Include(y => y.Semesters).OrderByDescending(y => y.StartDate).ToListAsync(ct);
        return years.Select(y => new SchoolYearDto(y.Id, y.Name, y.StartDate, y.EndDate, y.IsActive,
            y.Semesters.OrderBy(s => s.StartDate).Select(s => new SchoolSemesterDto(s.Id, s.Name, s.Term, s.StartDate, s.EndDate, s.IsCurrent)).ToList())).ToList();
    }

    public async Task<Guid> Handle(SetUpSchoolYearCommand request, CancellationToken ct)
    {
        string name = request.Name.Trim();
        if (await _db.AcademicCalendarYears.AnyAsync(y => y.Name == name, ct))
            throw new InvalidOperationException($"A school year called \"{name}\" already exists.");
        var start = request.FirstSemesterStart;
        var end = request.SecondSemesterEnd;
        if (await _db.AcademicCalendarYears.AnyAsync(y => y.StartDate <= end && start <= y.EndDate, ct))
            throw new InvalidOperationException("These dates overlap another school year.");

        var year = new AcademicCalendarYear(name, start, end, isActive: false);
        _db.AcademicCalendarYears.Add(year);
        await _db.SaveChangesAsync(ct);

        var first = NewSemester(year.Id, $"First semester {name}", SemesterTerm.FirstSemester, request.FirstSemesterStart, request.FirstSemesterEnd);
        var second = NewSemester(year.Id, $"Second semester {name}", SemesterTerm.SecondSemester, request.SecondSemesterStart, request.SecondSemesterEnd);
        _db.Semesters.AddRange(first, second);
        await _db.SaveChangesAsync(ct);

        if (request.MakeCurrent)
        {
            var today = ClassRules.Today;
            await MakeCurrentAsync(second.StartDate <= today && today <= second.EndDate ? second : first, ct);
        }
        return year.Id;
    }

    /// <summary>Schools do not self-register: the registration and add/drop dates are set to the semester start and not used.</summary>
    private static Semester NewSemester(Guid yearId, string name, SemesterTerm term, DateOnly start, DateOnly end)
    {
        var startUtc = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        return new Semester(yearId, name, term, start, end,
            registrationStartDateUtc: startUtc.AddDays(-14), registrationEndDateUtc: startUtc, addDropDeadlineUtc: startUtc,
            gradeSubmissionDeadlineUtc: end.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(14));
    }

    public async Task<bool> Handle(SetCurrentSemesterCommand request, CancellationToken ct)
    {
        var semester = await _db.Semesters.FirstOrDefaultAsync(s => s.Id == request.SemesterId, ct)
                       ?? throw new KeyNotFoundException("Semester not found.");
        await MakeCurrentAsync(semester, ct);
        return true;
    }

    /// <summary>Exactly one current semester, and its year the one active year.</summary>
    private async Task MakeCurrentAsync(Semester semester, CancellationToken ct)
    {
        foreach (var s in await _db.Semesters.Where(s => s.IsCurrent && s.Id != semester.Id).ToListAsync(ct)) s.SetCurrent(false);
        semester.SetCurrent(true);
        foreach (var y in await _db.AcademicCalendarYears.ToListAsync(ct)) if (y.IsActive != (y.Id == semester.AcademicCalendarYearId)) y.SetActive(y.Id == semester.AcademicCalendarYearId);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<int> Handle(SetUpGradesCommand request, CancellationToken ct)
    {
        var departmentId = await _db.Programs.Where(p => p.Kind == ProgramKind.GradeLevel).Select(p => (Guid?)p.DepartmentId).FirstOrDefaultAsync(ct)
                           ?? await _db.Departments.Where(d => d.Code == "GEN").Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct);
        if (departmentId == null)
        {
            var school = new Department("GEN", "General Education");
            _db.Departments.Add(school);
            await _db.SaveChangesAsync(ct);
            departmentId = school.Id;
        }

        var existing = await _db.Programs.Where(p => p.GradeOrder != null).Select(p => p.GradeOrder!.Value).ToListAsync(ct);
        int created = 0;
        for (int g = request.LowestGrade; g <= request.HighestGrade; g++)
        {
            if (existing.Contains(g)) continue;
            _db.Programs.Add(Program.CreateGradeLevel(departmentId.Value, g));
            created++;
        }
        await _db.SaveChangesAsync(ct);
        return created;
    }

    public async Task<List<GradeLevelDto>> Handle(GetGradeLevelsQuery request, CancellationToken ct)
    {
        var yearId = await ClassRules.CurrentYearIdAsync(_db, ct);
        var grades = await _db.Programs.AsNoTracking().Where(p => p.Kind == ProgramKind.GradeLevel && p.GradeOrder != null)
            .OrderBy(p => p.GradeOrder).ToListAsync(ct);
        var subjects = await _db.GradeSubjects.AsNoTracking().Include(g => g.Course).OrderBy(g => g.SortOrder).ThenBy(g => g.Course.Code).ToListAsync(ct);
        var pupils = await _db.Students.AsNoTracking().Where(s => s.GraduationDate == null).GroupBy(s => s.ProgramId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var classes = await _db.ClassGroups.AsNoTracking().Where(c => c.AcademicCalendarYearId == yearId).GroupBy(c => c.ProgramId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return grades.Select(p => new GradeLevelDto(p.Id, p.GradeOrder!.Value, p.Code, p.Name, p.Stage ?? Program.StageForGrade(p.GradeOrder!.Value),
            pupils.GetValueOrDefault(p.Id), classes.GetValueOrDefault(p.Id),
            subjects.Where(s => s.ProgramId == p.Id).Select(s => new GradeSubjectDto(s.Id, s.CourseId, s.Course.Code, s.Course.Title, s.PeriodsPerWeek)).ToList())).ToList();
    }

    public async Task<GradeSubjectDto> Handle(AddGradeSubjectCommand request, CancellationToken ct)
    {
        var grade = await _db.Programs.FirstOrDefaultAsync(p => p.Id == request.ProgramId && p.Kind == ProgramKind.GradeLevel, ct)
                    ?? throw new KeyNotFoundException("Grade not found.");
        string code = $"{grade.Code}-{request.Code.Trim().ToUpperInvariant()}";
        string title = request.Title.Trim();

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Code == code, ct);
        if (course != null && await _db.GradeSubjects.AnyAsync(g => g.CourseId == course.Id, ct))
            throw new InvalidOperationException($"{grade.Name} already has the subject {code}.");
        if (course == null)
        {
            // Credits hold the periods per week, so teaching-load reports count periods for school subjects.
            course = new Course(grade.DepartmentId, code, title, $"{title} for {grade.Name}.", request.PeriodsPerWeek, request.PeriodsPerWeek, 0);
            _db.Courses.Add(course);
        }
        else
        {
            course.Update(title, course.Description, request.PeriodsPerWeek, request.PeriodsPerWeek, 0, false);
            if (!course.IsActive) course.SetActive(true);
        }
        int order = await _db.GradeSubjects.CountAsync(g => g.ProgramId == grade.Id, ct);
        var subject = new GradeSubject(grade.Id, course.Id, request.PeriodsPerWeek, order);
        _db.GradeSubjects.Add(subject);
        await _db.SaveChangesAsync(ct);

        // Classes already running take the new subject too, so every class of a grade has the same subjects.
        var openYearIds = await _db.Semesters.Where(s => s.EndDate >= ClassRules.Today).Select(s => s.AcademicCalendarYearId).Distinct().ToListAsync(ct);
        var classes = await _db.ClassGroups.Where(c => c.ProgramId == grade.Id && openYearIds.Contains(c.AcademicCalendarYearId)).ToListAsync(ct);
        foreach (var cls in classes)
        {
            var sections = (await ClassRules.EnsureSubjectClassesAsync(_db, cls, ct)).Where(s => s.CourseId == course.Id).ToList();
            var members = await _db.ClassGroupMembers.Where(m => m.ClassGroupId == cls.Id && m.LeftOn == null).Select(m => m.StudentId).ToListAsync(ct);
            foreach (var studentId in members) await ClassRules.EnrolAsync(_db, studentId, sections, ct);
        }
        await _db.SaveChangesAsync(ct);

        return new GradeSubjectDto(subject.Id, course.Id, course.Code, course.Title, subject.PeriodsPerWeek);
    }

    public async Task<bool> Handle(UpdateGradeSubjectCommand request, CancellationToken ct)
    {
        var subject = await _db.GradeSubjects.Include(g => g.Course).FirstOrDefaultAsync(g => g.Id == request.GradeSubjectId, ct)
                      ?? throw new KeyNotFoundException("Subject not found.");
        subject.SetPeriods(request.PeriodsPerWeek);
        subject.Course.Update(request.Title, subject.Course.Description, request.PeriodsPerWeek, request.PeriodsPerWeek, 0, false);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Handle(RemoveGradeSubjectCommand request, CancellationToken ct)
    {
        var subject = await _db.GradeSubjects.Include(g => g.Course).FirstOrDefaultAsync(g => g.Id == request.GradeSubjectId, ct)
                      ?? throw new KeyNotFoundException("Subject not found.");
        var sections = await _db.CourseSections.Where(s => s.CourseId == subject.CourseId).ToListAsync(ct);
        if (await ClassRules.SectionsInUseAsync(_db, sections.Select(s => s.Id).ToList(), ct))
            throw new InvalidOperationException($"{subject.Course.Title} already has pupils, marks, coursework or attendance, so it cannot be removed.");

        _db.CourseSections.RemoveRange(sections);
        _db.GradeSubjects.Remove(subject);
        subject.Course.SetActive(false);
        await _db.SaveChangesAsync(ct);
        return true;
    }
}

// ---------- Classes and placement ----------

public class ClassGroupHandlers :
    IRequestHandler<GetClassGroupsQuery, List<ClassGroupSummaryDto>>,
    IRequestHandler<GetClassGroupQuery, ClassGroupDetailDto>,
    IRequestHandler<CreateClassGroupCommand, Guid>,
    IRequestHandler<UpdateClassGroupCommand, bool>,
    IRequestHandler<DeleteClassGroupCommand, bool>,
    IRequestHandler<UpdateSubjectClassCommand, bool>,
    IRequestHandler<GetUnplacedPupilsQuery, List<UnplacedPupilDto>>,
    IRequestHandler<PlacePupilsCommand, PlacementResultDto>,
    IRequestHandler<RemovePupilFromClassCommand, bool>,
    IRequestHandler<GetTeacherLookupQuery, List<TeacherLookupDto>>
{
    private readonly ISMSDbContext _db;
    public ClassGroupHandlers(ISMSDbContext db) => _db = db;

    private async Task<ClassGroup> LoadAsync(Guid id, CancellationToken ct) =>
        await _db.ClassGroups.Include(c => c.Grade).Include(c => c.Year).FirstOrDefaultAsync(c => c.Id == id, ct)
        ?? throw new KeyNotFoundException("Class not found.");

    private async Task<List<ClassGroupSummaryDto>> SummariesAsync(IQueryable<ClassGroup> query, CancellationToken ct)
    {
        var rows = await query.AsNoTracking()
            .Select(c => new
            {
                c.Id, c.AcademicCalendarYearId, YearName = c.Year.Name, c.ProgramId, GradeOrder = c.Grade.GradeOrder ?? 0, GradeName = c.Grade.Name,
                c.Name, c.SectionCode, c.HomeroomTeacherUserId,
                Teacher = c.HomeroomTeacher == null ? null : c.HomeroomTeacher.FirstName + " " + c.HomeroomTeacher.LastName,
                c.RoomNumber, c.Capacity, Pupils = c.Members.Count(m => m.LeftOn == null)
            }).ToListAsync(ct);
        return rows.OrderBy(r => r.GradeOrder).ThenBy(r => r.Name)
            .Select(r => new ClassGroupSummaryDto(r.Id, r.AcademicCalendarYearId, r.YearName, r.ProgramId, r.GradeOrder, r.GradeName, r.Name,
                ClassRules.DisplayName(r.GradeName, r.Name), r.SectionCode, r.HomeroomTeacherUserId, r.Teacher, r.RoomNumber, r.Capacity, r.Pupils)).ToList();
    }

    public async Task<List<ClassGroupSummaryDto>> Handle(GetClassGroupsQuery request, CancellationToken ct)
    {
        var yearId = request.YearId ?? await ClassRules.CurrentYearIdAsync(_db, ct);
        return yearId == null ? new List<ClassGroupSummaryDto>() : await SummariesAsync(_db.ClassGroups.Where(c => c.AcademicCalendarYearId == yearId), ct);
    }

    public async Task<ClassGroupDetailDto> Handle(GetClassGroupQuery request, CancellationToken ct)
    {
        var summary = (await SummariesAsync(_db.ClassGroups.Where(c => c.Id == request.ClassGroupId), ct)).FirstOrDefault()
                      ?? throw new KeyNotFoundException("Class not found.");

        var pupils = await _db.ClassGroupMembers.AsNoTracking().Where(m => m.ClassGroupId == request.ClassGroupId && m.LeftOn == null)
            .Select(m => new { m.StudentId, m.Student.StudentIdNumber, m.Student.User.FirstName, m.Student.User.LastName, m.JoinedOn })
            .ToListAsync(ct);

        var today = ClassRules.Today;
        var subjects = await _db.GradeSubjects.AsNoTracking().Include(g => g.Course).Where(g => g.ProgramId == summary.ProgramId)
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Course.Code).ToListAsync(ct);
        var sections = await _db.CourseSections.AsNoTracking()
            .Where(s => s.ClassGroupId == request.ClassGroupId && s.Semester.EndDate >= today)
            .Select(s => new
            {
                s.Id, s.CourseId, s.InstructorId, s.ScheduleDays, s.StartTime, s.EndTime, SemesterStart = s.Semester.StartDate,
                Teacher = s.Instructor == null ? null : s.Instructor.FirstName + " " + s.Instructor.LastName
            }).ToListAsync(ct);

        var subjectClasses = subjects.Select(g =>
        {
            var mine = sections.Where(s => s.CourseId == g.CourseId).OrderBy(s => s.SemesterStart).ToList();
            var first = mine.FirstOrDefault();
            return new SubjectClassDto(g.CourseId, g.Course.Code, g.Course.Title, g.PeriodsPerWeek, first?.InstructorId, first?.Teacher,
                first?.ScheduleDays ?? ScheduleDays.None, first?.StartTime ?? ClassRules.UnscheduledStart, first?.EndTime ?? ClassRules.UnscheduledEnd,
                first != null && first.ScheduleDays != ScheduleDays.None, mine.Select(s => s.Id).ToList());
        }).ToList();

        return new ClassGroupDetailDto(summary,
            pupils.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
                .Select(p => new ClassPupilDto(p.StudentId, p.StudentIdNumber, $"{p.FirstName} {p.LastName}".Trim(), p.JoinedOn)).ToList(),
            subjectClasses);
    }

    private async Task EnsureHomeroomFreeAsync(Guid? teacherId, Guid yearId, Guid? exceptClassId, CancellationToken ct)
    {
        if (teacherId == null) return;
        await ClassRules.EnsureTeacherAsync(_db, teacherId.Value, ct);
        var other = await _db.ClassGroups.Include(c => c.Grade)
            .FirstOrDefaultAsync(c => c.AcademicCalendarYearId == yearId && c.HomeroomTeacherUserId == teacherId && c.Id != exceptClassId, ct);
        if (other != null)
            throw new InvalidOperationException($"This teacher is already the homeroom teacher of {ClassRules.DisplayName(other.Grade.Name, other.Name)} this year.");
    }

    private async Task EnsureRoomFreeAsync(string room, Guid yearId, Guid? exceptClassId, CancellationToken ct)
    {
        var r = room.Trim();
        if (r.Length == 0 || r.Equals("TBA", StringComparison.OrdinalIgnoreCase)) return;
        var others = await _db.ClassGroups.Include(c => c.Grade).Where(c => c.AcademicCalendarYearId == yearId && c.Id != exceptClassId).ToListAsync(ct);
        var clash = others.FirstOrDefault(c => c.RoomNumber.Equals(r, StringComparison.OrdinalIgnoreCase));
        if (clash != null)
            throw new InvalidOperationException($"{r} is already the room of {ClassRules.DisplayName(clash.Grade.Name, clash.Name)} this year.");
    }

    public async Task<Guid> Handle(CreateClassGroupCommand request, CancellationToken ct)
    {
        var year = await _db.AcademicCalendarYears.FirstOrDefaultAsync(y => y.Id == request.YearId, ct)
                   ?? throw new KeyNotFoundException("School year not found.");
        var grade = await _db.Programs.FirstOrDefaultAsync(p => p.Id == request.ProgramId && p.Kind == ProgramKind.GradeLevel, ct)
                    ?? throw new KeyNotFoundException("Grade not found.");
        if ((await ClassRules.OpenSemestersAsync(_db, year.Id, ct)).Count == 0)
            throw new InvalidOperationException($"The school year {year.Name} has no semester that is still running. Set up its semesters first.");

        string name = ClassGroup.NormaliseName(request.Name);
        if (await _db.ClassGroups.AnyAsync(c => c.AcademicCalendarYearId == year.Id && c.ProgramId == grade.Id && c.Name == name, ct))
            throw new InvalidOperationException($"{ClassRules.DisplayName(grade.Name, name)} already exists for {year.Name}.");
        await EnsureHomeroomFreeAsync(request.HomeroomTeacherUserId, year.Id, null, ct);
        await EnsureRoomFreeAsync(request.RoomNumber, year.Id, null, ct);

        var cls = new ClassGroup(year.Id, grade, name, request.RoomNumber, request.Capacity, request.HomeroomTeacherUserId);
        _db.ClassGroups.Add(cls);
        await _db.SaveChangesAsync(ct);
        await ClassRules.EnsureSubjectClassesAsync(_db, cls, ct);
        return cls.Id;
    }

    public async Task<bool> Handle(UpdateClassGroupCommand request, CancellationToken ct)
    {
        var cls = await LoadAsync(request.ClassGroupId, ct);
        int pupils = await _db.ClassGroupMembers.CountAsync(m => m.ClassGroupId == cls.Id && m.LeftOn == null, ct);
        if (request.Capacity < pupils)
            throw new InvalidOperationException($"{ClassRules.DisplayName(cls.Grade.Name, cls.Name)} already has {pupils} pupils; its size cannot be set below that.");
        await EnsureHomeroomFreeAsync(request.HomeroomTeacherUserId, cls.AcademicCalendarYearId, cls.Id, ct);
        await EnsureRoomFreeAsync(request.RoomNumber, cls.AcademicCalendarYearId, cls.Id, ct);

        cls.Update(request.RoomNumber, request.Capacity, request.HomeroomTeacherUserId);
        var today = ClassRules.Today;
        foreach (var section in await _db.CourseSections.Where(s => s.ClassGroupId == cls.Id && s.Semester.EndDate >= today).ToListAsync(ct))
            section.SetRoomAndCapacity(cls.RoomNumber, cls.Capacity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Handle(DeleteClassGroupCommand request, CancellationToken ct)
    {
        var cls = await LoadAsync(request.ClassGroupId, ct);
        if (await _db.ClassGroupMembers.AnyAsync(m => m.ClassGroupId == cls.Id, ct) ||
            await _db.DailyAttendanceRecords.AnyAsync(a => a.ClassGroupId == cls.Id, ct))
            throw new InvalidOperationException("This class has had pupils, so it cannot be deleted. Move its pupils to another class instead.");
        var sections = await _db.CourseSections.Where(s => s.ClassGroupId == cls.Id).ToListAsync(ct);
        if (await ClassRules.SectionsInUseAsync(_db, sections.Select(s => s.Id).ToList(), ct))
            throw new InvalidOperationException("This class's subjects already have coursework or attendance, so it cannot be deleted.");
        _db.CourseSections.RemoveRange(sections);
        _db.ClassGroups.Remove(cls);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Handle(UpdateSubjectClassCommand request, CancellationToken ct)
    {
        var cls = await LoadAsync(request.ClassGroupId, ct);
        if (!await _db.GradeSubjects.AnyAsync(g => g.ProgramId == cls.ProgramId && g.CourseId == request.CourseId, ct))
            throw new KeyNotFoundException($"This subject is not taught in {cls.Grade.Name}.");
        if (request.TeacherUserId.HasValue) await ClassRules.EnsureTeacherAsync(_db, request.TeacherUserId.Value, ct);

        var mine = (await ClassRules.EnsureSubjectClassesAsync(_db, cls, ct)).Where(s => s.CourseId == request.CourseId).ToList();
        if (mine.Count == 0) throw new InvalidOperationException($"The school year {cls.Year.Name} has no semester that is still running.");

        var days = request.ScheduleDays;
        var start = days == ScheduleDays.None ? ClassRules.UnscheduledStart : request.StartTime;
        var end = days == ScheduleDays.None ? ClassRules.UnscheduledEnd : request.EndTime;
        string className = ClassRules.DisplayName(cls.Grade.Name, cls.Name);

        if (days != ScheduleDays.None)
        {
            var mineIds = mine.Select(s => s.Id).ToList();
            var semesterIds = mine.Select(s => s.SemesterId).Distinct().ToList();
            var others = await _db.CourseSections.Include(s => s.Course)
                .Where(s => semesterIds.Contains(s.SemesterId) && !mineIds.Contains(s.Id)).ToListAsync(ct);
            foreach (var section in mine)
            {
                var sameTerm = others.Where(o => o.SemesterId == section.SemesterId && o.HasTimeConflictWith(days, start, end)).ToList();
                var classClash = sameTerm.FirstOrDefault(o => o.ClassGroupId == cls.Id);
                if (classClash != null)
                    throw new InvalidOperationException($"Timetable clash: {className} already has {classClash.Course.Title} at that time.");
                var teacherClash = request.TeacherUserId.HasValue ? sameTerm.FirstOrDefault(o => o.InstructorId == request.TeacherUserId) : null;
                if (teacherClash != null)
                    throw new InvalidOperationException($"Timetable clash: this teacher already teaches {teacherClash.Course.Title} ({teacherClash.SectionNumber}) at that time.");
                bool realRoom = cls.RoomNumber.Length > 0 && !cls.RoomNumber.Equals("TBA", StringComparison.OrdinalIgnoreCase);
                var roomClash = realRoom ? sameTerm.FirstOrDefault(o => o.ClassGroupId != cls.Id && o.RoomNumber.Equals(cls.RoomNumber, StringComparison.OrdinalIgnoreCase)) : null;
                if (roomClash != null)
                    throw new InvalidOperationException($"Timetable clash: {cls.RoomNumber} is used by {roomClash.Course.Title} ({roomClash.SectionNumber}) at that time.");
            }
        }

        foreach (var section in mine)
        {
            section.AssignInstructor(request.TeacherUserId);
            section.UpdateSchedule(cls.RoomNumber, days, start, end, Math.Max(cls.Capacity, section.CurrentEnrollment));
        }
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<List<UnplacedPupilDto>> Handle(GetUnplacedPupilsQuery request, CancellationToken ct)
    {
        var cls = await LoadAsync(request.ClassGroupId, ct);
        var rows = await _db.Students.AsNoTracking()
            .Where(s => s.ProgramId == cls.ProgramId && s.GraduationDate == null && s.User.IsActive &&
                        !_db.ClassGroupMembers.Any(m => m.StudentId == s.Id && m.AcademicCalendarYearId == cls.AcademicCalendarYearId && m.LeftOn == null))
            .Select(s => new { s.Id, s.StudentIdNumber, s.User.FirstName, s.User.LastName }).ToListAsync(ct);
        return rows.OrderBy(r => r.LastName).ThenBy(r => r.FirstName)
            .Select(r => new UnplacedPupilDto(r.Id, r.StudentIdNumber, $"{r.FirstName} {r.LastName}".Trim())).ToList();
    }

    public async Task<PlacementResultDto> Handle(PlacePupilsCommand request, CancellationToken ct)
    {
        var cls = await LoadAsync(request.ClassGroupId, ct);
        string className = ClassRules.DisplayName(cls.Grade.Name, cls.Name);
        var targetSections = await ClassRules.EnsureSubjectClassesAsync(_db, cls, ct);
        if ((await ClassRules.OpenSemestersAsync(_db, cls.AcademicCalendarYearId, ct)).Count == 0)
            throw new InvalidOperationException($"The school year {cls.Year.Name} has ended, so pupils cannot be placed in its classes.");

        var students = await _db.Students.Include(s => s.User).Where(s => request.StudentIds.Contains(s.Id)).ToListAsync(ct);
        if (students.Count != request.StudentIds.Count) throw new KeyNotFoundException("One or more pupils were not found.");
        var wrongGrade = students.FirstOrDefault(s => s.ProgramId != cls.ProgramId);
        if (wrongGrade != null)
            throw new InvalidOperationException($"{wrongGrade.User.FullName} is not in {cls.Grade.Name}. Pupils change grade through promotion, not by placement.");
        var finished = students.FirstOrDefault(s => s.IsGraduated);
        if (finished != null) throw new InvalidOperationException($"{finished.User.FullName} has completed school.");

        var current = await _db.ClassGroupMembers.Include(m => m.ClassGroup).ThenInclude(c => c.Grade)
            .Where(m => request.StudentIds.Contains(m.StudentId) && m.AcademicCalendarYearId == cls.AcademicCalendarYearId && m.LeftOn == null)
            .ToListAsync(ct);
        int already = current.Count(m => m.ClassGroupId == cls.Id);
        int joining = students.Count - already;
        int size = await _db.ClassGroupMembers.CountAsync(m => m.ClassGroupId == cls.Id && m.LeftOn == null, ct);
        if (size + joining > cls.Capacity)
            throw new InvalidOperationException($"{className} has room for {cls.Capacity - size} more pupil(s); {joining} were selected.");

        var today = ClassRules.Today;
        var currentSemesterId = await _db.Semesters.Where(s => s.IsCurrent && s.AcademicCalendarYearId == cls.AcademicCalendarYearId)
            .Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
        int placed = 0, moved = 0;
        foreach (var student in students)
        {
            var membership = current.FirstOrDefault(m => m.StudentId == student.Id);
            if (membership?.ClassGroupId == cls.Id) continue;

            if (membership != null)
            {
                await MoveEnrolmentsAsync(student.Id, membership.ClassGroupId, targetSections, className, ct);
                membership.Leave(today, $"Moved to {className}");
                await _db.SaveChangesAsync(ct); // the old place must close before the new one opens (one active place per year)
                moved++;
            }
            else placed++;

            // A first placement covers the whole year, so the register can be filled in for days before the registrar placed
            // the pupil; a move starts today, so the pupil is never on two classes' registers for the same day.
            _db.ClassGroupMembers.Add(new ClassGroupMember(cls, student.Id, membership == null && !await HadPlaceThisYearAsync(student.Id, cls.AcademicCalendarYearId, ct)
                ? cls.Year.StartDate : today));
            await ClassRules.EnrolAsync(_db, student.Id, targetSections, ct);
            if (currentSemesterId.HasValue && student.CurrentSemesterId != currentSemesterId) student.SetCurrentSemester(currentSemesterId.Value);
            await _db.SaveChangesAsync(ct);
        }
        return new PlacementResultDto(placed, moved, already);
    }

    private Task<bool> HadPlaceThisYearAsync(Guid studentId, Guid yearId, CancellationToken ct) =>
        _db.ClassGroupMembers.AnyAsync(m => m.StudentId == studentId && m.AcademicCalendarYearId == yearId, ct);

    /// <summary>
    /// Moves a pupil's enrolments (and the marks on them) from the old class's subject classes to the new class's ones,
    /// for semesters that have not ended. Finished semesters stay with the class the pupil was in.
    /// </summary>
    private async Task MoveEnrolmentsAsync(Guid studentId, Guid oldClassId, List<CourseSection> targets, string newClassName, CancellationToken ct)
    {
        var today = ClassRules.Today;
        var oldSections = await _db.CourseSections.Where(s => s.ClassGroupId == oldClassId && s.Semester.EndDate >= today).ToListAsync(ct);
        var oldIds = oldSections.Select(s => s.Id).ToList();
        var enrolments = await _db.Enrollments.Include(e => e.GradeRecord)
            .Where(e => e.StudentId == studentId && oldIds.Contains(e.CourseSectionId) && e.Status == EnrollmentStatus.Enrolled).ToListAsync(ct);
        var targetIds = targets.Select(t => t.Id).ToList();
        var atTarget = await _db.Enrollments.Where(e => e.StudentId == studentId && targetIds.Contains(e.CourseSectionId)).ToListAsync(ct);

        foreach (var e in enrolments)
        {
            var from = oldSections.First(s => s.Id == e.CourseSectionId);
            var to = targets.FirstOrDefault(t => t.CourseId == from.CourseId && t.SemesterId == from.SemesterId);
            from.DecrementEnrollment();
            if (to == null || atTarget.Any(x => x.CourseSectionId == to.Id))
            {
                // No matching subject class, or the pupil was in it before (moved away and back): the old place closes and
                // EnrolAsync reopens the earlier enrolment in the new class.
                e.Withdraw($"Moved to {newClassName}");
                continue;
            }
            e.MoveToSection(to.Id);
            e.GradeRecord?.MoveToSection(to.Id);
            to.IncrementEnrollment();
        }
    }

    public async Task<bool> Handle(RemovePupilFromClassCommand request, CancellationToken ct)
    {
        var cls = await LoadAsync(request.ClassGroupId, ct);
        var membership = await _db.ClassGroupMembers.FirstOrDefaultAsync(m => m.ClassGroupId == cls.Id && m.StudentId == request.StudentId && m.LeftOn == null, ct)
                         ?? throw new KeyNotFoundException("This pupil is not in the class.");
        var today = ClassRules.Today;
        var sections = await _db.CourseSections.Where(s => s.ClassGroupId == cls.Id && s.Semester.EndDate >= today).ToListAsync(ct);
        var ids = sections.Select(s => s.Id).ToList();
        foreach (var e in await _db.Enrollments.Where(e => e.StudentId == request.StudentId && ids.Contains(e.CourseSectionId) && e.Status == EnrollmentStatus.Enrolled).ToListAsync(ct))
        {
            e.Withdraw(request.Reason);
            sections.First(s => s.Id == e.CourseSectionId).DecrementEnrollment();
        }
        membership.Leave(today, request.Reason);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<List<TeacherLookupDto>> Handle(GetTeacherLookupQuery request, CancellationToken ct)
    {
        var yearId = await ClassRules.CurrentYearIdAsync(_db, ct);
        var homerooms = await _db.ClassGroups.AsNoTracking().Where(c => c.AcademicCalendarYearId == yearId && c.HomeroomTeacherUserId != null)
            .Select(c => new { c.HomeroomTeacherUserId, GradeName = c.Grade.Name, c.Name }).ToListAsync(ct);
        var teachers = await _db.UserRoles.AsNoTracking().Where(ur => ur.Role.RoleType == UserRoleType.Teacher && ur.User.IsActive)
            .Select(ur => new { ur.UserId, ur.User.FirstName, ur.User.LastName }).Distinct().ToListAsync(ct);
        return teachers.OrderBy(t => t.LastName).ThenBy(t => t.FirstName).Select(t =>
        {
            var h = homerooms.FirstOrDefault(x => x.HomeroomTeacherUserId == t.UserId);
            return new TeacherLookupDto(t.UserId, $"{t.FirstName} {t.LastName}".Trim(), h == null ? null : ClassRules.DisplayName(h.GradeName, h.Name));
        }).ToList();
    }
}

// ---------- Daily register ----------

public class DailyRegisterHandlers :
    IRequestHandler<GetHomeroomClassesQuery, List<HomeroomClassDto>>,
    IRequestHandler<GetDailyRegisterQuery, DailyRegisterDto>,
    IRequestHandler<SaveDailyRegisterCommand, int>,
    IRequestHandler<GetPupilClassQuery, PupilClassStatusDto>
{
    private readonly ISMSDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly INotifier _notifier;

    public DailyRegisterHandlers(ISMSDbContext db, ICurrentUserService current, INotifier notifier)
    {
        _db = db;
        _current = current;
        _notifier = notifier;
    }

    /// <summary>The homeroom teacher takes the register; school leaders and the registrar may look at it.</summary>
    private async Task<(ClassGroup cls, bool canEdit)> LoadRegisterClassAsync(Guid classGroupId, CancellationToken ct)
    {
        var cls = await _db.ClassGroups.Include(c => c.Grade).Include(c => c.Year).FirstOrDefaultAsync(c => c.Id == classGroupId, ct)
                  ?? throw new KeyNotFoundException("Class not found.");
        bool canEdit = (_current.UserId.HasValue && cls.HomeroomTeacherUserId == _current.UserId) || _current.IsInRole(nameof(UserRoleType.SuperAdmin));
        bool canRead = canEdit || _current.IsInRole(nameof(UserRoleType.Dean)) || _current.IsInRole(nameof(UserRoleType.DepartmentHead)) ||
                       _current.IsInRole(nameof(UserRoleType.AcademicVP)) || _current.IsInRole(nameof(UserRoleType.Registrar));
        if (!canRead) throw new ForbiddenAccessException("Only the class's homeroom teacher takes its register.");
        return (cls, canEdit);
    }

    private IQueryable<ClassGroupMember> OnRoll(Guid classGroupId, DateOnly date) =>
        _db.ClassGroupMembers.Where(m => m.ClassGroupId == classGroupId && m.JoinedOn <= date && (m.LeftOn == null || m.LeftOn > date));

    public async Task<List<HomeroomClassDto>> Handle(GetHomeroomClassesQuery request, CancellationToken ct)
    {
        var me = _current.UserId ?? throw new ForbiddenAccessException("Sign in to see your classes.");
        var today = ClassRules.Today;
        var classes = await _db.ClassGroups.AsNoTracking()
            .Where(c => c.HomeroomTeacherUserId == me && _db.Semesters.Any(s => s.AcademicCalendarYearId == c.AcademicCalendarYearId && s.EndDate >= today))
            .Select(c => new
            {
                c.Id, GradeName = c.Grade.Name, GradeOrder = c.Grade.GradeOrder ?? 0, c.Name, YearName = c.Year.Name, c.RoomNumber,
                Pupils = c.Members.Count(m => m.LeftOn == null),
                Taken = _db.DailyAttendanceRecords.Any(a => a.ClassGroupId == c.Id && a.Date == today)
            }).ToListAsync(ct);
        return classes.OrderBy(c => c.GradeOrder).ThenBy(c => c.Name)
            .Select(c => new HomeroomClassDto(c.Id, ClassRules.DisplayName(c.GradeName, c.Name), c.YearName, c.RoomNumber, c.Pupils, c.Taken)).ToList();
    }

    public async Task<DailyRegisterDto> Handle(GetDailyRegisterQuery request, CancellationToken ct)
    {
        var (cls, canEdit) = await LoadRegisterClassAsync(request.ClassGroupId, ct);
        var pupils = await OnRoll(cls.Id, request.Date)
            .Select(m => new { m.StudentId, m.Student.StudentIdNumber, m.Student.User.FirstName, m.Student.User.LastName }).ToListAsync(ct);
        var ids = pupils.Select(p => p.StudentId).ToList();
        var marks = await _db.DailyAttendanceRecords.AsNoTracking().Where(a => ids.Contains(a.StudentId) && a.Date == request.Date)
            .ToDictionaryAsync(a => a.StudentId, ct);

        var roster = pupils.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).Select(p =>
        {
            marks.TryGetValue(p.StudentId, out var m);
            return new DailyRegisterEntryDto(p.StudentId, p.StudentIdNumber, $"{p.FirstName} {p.LastName}".Trim(), m?.Status, m?.Note);
        }).ToList();
        bool weekend = request.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        return new DailyRegisterDto(cls.Id, ClassRules.DisplayName(cls.Grade.Name, cls.Name), request.Date, weekend, canEdit, roster);
    }

    public async Task<int> Handle(SaveDailyRegisterCommand request, CancellationToken ct)
    {
        var (cls, canEdit) = await LoadRegisterClassAsync(request.ClassGroupId, ct);
        if (!canEdit) throw new ForbiddenAccessException("Only the class's homeroom teacher takes its register.");
        if (request.Date < cls.Year.StartDate || request.Date > cls.Year.EndDate)
            throw new InvalidOperationException($"{request.Date:d MMM yyyy} is outside the school year {cls.Year.Name}.");

        var onRoll = await OnRoll(cls.Id, request.Date).Select(m => m.StudentId).ToListAsync(ct);
        if (request.Marks.Any(m => !onRoll.Contains(m.StudentId)))
            throw new InvalidOperationException("A pupil in this register is not in the class on that day.");

        var ids = request.Marks.Select(m => m.StudentId).ToList();
        var existing = await _db.DailyAttendanceRecords.Where(a => ids.Contains(a.StudentId) && a.Date == request.Date).ToDictionaryAsync(a => a.StudentId, ct);
        var pupils = await _db.Students.Where(s => ids.Contains(s.Id)).Select(s => new { s.Id, s.UserId, s.User.FirstName }).ToDictionaryAsync(s => s.Id, ct);
        var guardians = await _db.GuardianLinks.Where(l => ids.Contains(l.StudentId) && l.IsActive).Select(l => new { l.StudentId, l.GuardianUserId }).ToListAsync(ct);
        var me = _current.UserId ?? Guid.Empty;
        string className = ClassRules.DisplayName(cls.Grade.Name, cls.Name);

        foreach (var m in request.Marks)
        {
            bool newlyAbsent;
            if (existing.TryGetValue(m.StudentId, out var rec))
            {
                newlyAbsent = m.Status == AttendanceStatus.Absent && rec.Status != AttendanceStatus.Absent;
                rec.Update(cls.Id, m.Status, m.Note, me);
            }
            else
            {
                newlyAbsent = m.Status == AttendanceStatus.Absent;
                _db.DailyAttendanceRecords.Add(new DailyAttendanceRecord(cls.Id, m.StudentId, request.Date, m.Status, m.Note, me));
            }
            if (!newlyAbsent) continue;

            var pupil = pupils[m.StudentId];
            _notifier.Notify(pupil.UserId, "Marked absent",
                $"You were marked absent from {className} on {request.Date:d MMM yyyy}. If this is a mistake, speak to your homeroom teacher.");
            foreach (var g in guardians.Where(g => g.StudentId == m.StudentId))
                _notifier.Notify(g.GuardianUserId, "Absent from school",
                    $"{pupil.FirstName} was marked absent from {className} on {request.Date:d MMM yyyy}. If this is a mistake, please contact the school.");
        }

        await _db.SaveChangesAsync(ct);
        return request.Marks.Count;
    }

    public async Task<PupilClassStatusDto> Handle(GetPupilClassQuery request, CancellationToken ct)
    {
        var yearId = await ClassRules.CurrentYearIdAsync(_db, ct);
        var membership = await _db.ClassGroupMembers.AsNoTracking()
            .Where(m => m.StudentId == request.StudentId && m.LeftOn == null)
            .OrderByDescending(m => m.AcademicCalendarYearId == yearId).ThenByDescending(m => m.JoinedOn)
            .Select(m => new
            {
                m.ClassGroupId, GradeName = m.ClassGroup.Grade.Name, m.ClassGroup.Name, YearName = m.ClassGroup.Year.Name,
                m.ClassGroup.Year.StartDate, m.ClassGroup.Year.EndDate, m.ClassGroup.RoomNumber,
                Teacher = m.ClassGroup.HomeroomTeacher == null ? null : m.ClassGroup.HomeroomTeacher.FirstName + " " + m.ClassGroup.HomeroomTeacher.LastName
            }).FirstOrDefaultAsync(ct);
        if (membership == null) return new PupilClassStatusDto(false, null);

        var marks = await _db.DailyAttendanceRecords.AsNoTracking()
            .Where(a => a.StudentId == request.StudentId && a.Date >= membership.StartDate && a.Date <= membership.EndDate)
            .Select(a => new { a.Date, a.Status }).ToListAsync(ct);
        int present = marks.Count(a => a.Status == AttendanceStatus.Present), late = marks.Count(a => a.Status == AttendanceStatus.Late);
        int absent = marks.Count(a => a.Status == AttendanceStatus.Absent), excused = marks.Count(a => a.Status == AttendanceStatus.Excused);
        int counted = marks.Count - excused; // excused days do not count against the pupil; late counts as attended
        double pct = counted == 0 ? 100 : Math.Round(100.0 * (present + late) / counted, 1);
        var recent = marks.Where(a => a.Status == AttendanceStatus.Absent).Select(a => a.Date).OrderByDescending(d => d).Take(5).ToList();

        return new PupilClassStatusDto(true, new PupilClassDto(membership.ClassGroupId, ClassRules.DisplayName(membership.GradeName, membership.Name),
            membership.GradeName, membership.YearName, membership.RoomNumber, membership.Teacher,
            new PupilAttendanceSummaryDto(marks.Count, present, late, absent, excused, pct, recent)));
    }
}
