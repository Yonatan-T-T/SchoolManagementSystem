using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Attendance;
using SMS.Application.Features.Classes;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

/// <summary>K-12 phase B: school years, grade subjects, classes, placement, moving pupils and the daily register.</summary>
public class ClassesTests
{
    /// <summary>The signed-in user, changeable during a test (the register depends on who is the homeroom teacher).</summary>
    private sealed class SwitchableUser : ICurrentUserService
    {
        private string[] _roles = { "Registrar" };
        public Guid? UserId { get; private set; } = Guid.NewGuid();
        public void SignInAs(Guid? userId, params string[] roles) { UserId = userId; _roles = roles; }
        public string? Email => null;
        public string? Role => _roles.FirstOrDefault();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "tests";
        public IReadOnlyList<string> Roles => _roles;
        public bool IsAuthenticated => UserId.HasValue;
        public bool IsInRole(string role) => _roles.Contains(role, StringComparer.OrdinalIgnoreCase);
        public Guid? StudentId => null;
        public Guid? FacultyId => null;
        public Guid? DepartmentId => null;
    }

    private sealed record School(
        TestHarness H, SwitchableUser User, Guid YearId, Guid FirstSemesterId, Guid SecondSemesterId, Guid Grade7Id, Guid Grade8Id,
        Guid MathCourseId, Guid EnglishCourseId, Guid TeacherA, Guid TeacherB, List<Guid> Pupils, Guid Grade8Pupil, Guid GuardianUserId) : IDisposable
    {
        public IMediator Mediator(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<IMediator>();
        public void Dispose() => H.Dispose();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<User> AddUserAsync(SMSDbContext db, string email, string first, string last, Role? role)
    {
        var user = new User(email, "not-a-real-hash", first, last);
        db.Users.Add(user);
        if (role != null) db.UserRoles.Add(new UserRole(user.Id, role.Id));
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>A K-12 school with Grades 7 and 8, a running school year, two Grade 7 subjects, two teachers and three Grade 7 pupils.</summary>
    private static async Task<School> SchoolAsync(InstitutionMode mode = InstitutionMode.K12)
    {
        var user = new SwitchableUser();
        var h = new TestHarness(services =>
        {
            services.Configure<InstitutionOptions>(o => o.Mode = mode);
            services.AddSingleton<ICurrentUserService>(user);
        });
        if (mode != InstitutionMode.K12)
            return new School(h, user, default, default, default, default, default, default, default, default, default, new(), default, default);

        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();

        Assert.Equal(2, await m.Send(new SetUpGradesCommand(7, 8)));
        var yearId = await m.Send(new SetUpSchoolYearCommand("2026/27", Today.AddDays(-30), Today.AddDays(60), Today.AddDays(70), Today.AddDays(200), MakeCurrent: true));
        var semesters = await db.Semesters.Where(s => s.AcademicCalendarYearId == yearId).OrderBy(s => s.StartDate).ToListAsync();
        var grade7 = await db.Programs.FirstAsync(p => p.GradeOrder == 7);
        var grade8 = await db.Programs.FirstAsync(p => p.GradeOrder == 8);
        var math = await m.Send(new AddGradeSubjectCommand(grade7.Id, "math", "Mathematics", 5));
        var english = await m.Send(new AddGradeSubjectCommand(grade7.Id, "ENG", "English", 4));
        Assert.Equal("G07-MATH", math.Code);

        var teacherRole = new Role(UserRoleType.Teacher, "Teacher");
        var studentRole = new Role(UserRoleType.Student, "Student");
        var guardianRole = new Role(UserRoleType.Guardian, "Guardian");
        db.Roles.AddRange(teacherRole, studentRole, guardianRole);
        await db.SaveChangesAsync();
        var teacherA = await AddUserAsync(db, "meron@school.test", "Meron", "Bekele", teacherRole);
        var teacherB = await AddUserAsync(db, "selam@school.test", "Selam", "Getachew", teacherRole);

        var pupils = new List<Guid>();
        foreach (var (first, n) in new[] { ("Hana", 1), ("Abel", 2), ("Liya", 3) })
        {
            var u = await AddUserAsync(db, $"{first.ToLowerInvariant()}@school.test", first, "Pupil", studentRole);
            var s = new Student(u.Id, $"STU-7-{n}", grade7.Id, Today.AddYears(-1));
            db.Students.Add(s);
            pupils.Add(s.Id);
        }
        var g8User = await AddUserAsync(db, "dawit@school.test", "Dawit", "Pupil", studentRole);
        var g8 = new Student(g8User.Id, "STU-8-1", grade8.Id, Today.AddYears(-2));
        db.Students.Add(g8);
        var guardian = await AddUserAsync(db, "tesfaye@school.test", "Tesfaye", "Alemu", guardianRole);
        db.GuardianLinks.Add(new GuardianLink(guardian.Id, pupils[0], "Father", guardian.Id));
        await db.SaveChangesAsync();

        return new School(h, user, yearId, semesters[0].Id, semesters[1].Id, grade7.Id, grade8.Id, math.CourseId, english.CourseId,
            teacherA.Id, teacherB.Id, pupils, g8.Id, guardian.Id);
    }

    private static async Task<Guid> CreateClassAsync(School s, string name, Guid? homeroom, string room, int capacity = 40)
    {
        using var scope = s.H.NewScope();
        return await s.Mediator(scope).Send(new CreateClassGroupCommand(s.YearId, s.Grade7Id, name, room, capacity, homeroom));
    }

    // ---------- Gate ----------

    [Fact]
    public async Task AUniversity_RefusesEveryClassRequest()
    {
        using var s = await SchoolAsync(InstitutionMode.University);
        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);
        Assert.Equal(InstitutionFeature.Classes, (await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new GetClassGroupsQuery()))).Feature);
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new SetUpGradesCommand(1, 12)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new GetPupilClassQuery(Guid.NewGuid())));
        Assert.False(await scope.ServiceProvider.GetRequiredService<SMSDbContext>().Programs.AnyAsync());
    }

    // ---------- School year and grades ----------

    [Fact]
    public async Task SchoolYear_HasTwoSemesters_AndOneCurrentSemesterSchoolWide()
    {
        using var s = await SchoolAsync();
        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);
        var year = Assert.Single(await m.Send(new GetSchoolYearsQuery()));
        Assert.Equal(new[] { SemesterTerm.FirstSemester, SemesterTerm.SecondSemester }, year.Semesters.Select(x => x.Term));
        Assert.True(year.IsActive);
        Assert.True(year.Semesters[0].IsCurrent);

        await m.Send(new SetCurrentSemesterCommand(s.SecondSemesterId));
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.Equal(s.SecondSemesterId, (await db.Semesters.SingleAsync(x => x.IsCurrent)).Id);

        // Overlapping years and duplicate names are refused; grades already set up are kept.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            m.Send(new SetUpSchoolYearCommand("Other", Today, Today.AddDays(30), Today.AddDays(40), Today.AddDays(90), false)));
        Assert.Equal(0, await m.Send(new SetUpGradesCommand(7, 8)));
        Assert.Equal(13, await m.Send(new SetUpGradesCommand(-2, 12))); // KG 1 to Grade 12 is 15 grades; 7 and 8 exist
    }

    // ---------- Classes and placement ----------

    [Fact]
    public async Task CreatingAClass_MakesASubjectClassPerSubjectAndSemester_AndPlacementEnrolsInAll()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "a", s.TeacherA, "Room 7A");

        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var sections = await db.CourseSections.Where(x => x.ClassGroupId == classId).ToListAsync();
        Assert.Equal(4, sections.Count); // 2 subjects x 2 semesters
        Assert.All(sections, x => Assert.Equal("7A", x.SectionNumber));
        Assert.All(sections, x => Assert.Equal(ScheduleDays.None, x.ScheduleDays));

        Assert.Equal(3, (await m.Send(new GetUnplacedPupilsQuery(classId))).Count);
        var result = await m.Send(new PlacePupilsCommand(classId, new() { s.Pupils[0], s.Pupils[1] }));
        Assert.Equal(new PlacementResultDto(2, 0, 0), result);

        // Placement writes what course registration writes: an enrolment and a grade record per subject class, and the seat.
        Assert.Equal(4, await db.Enrollments.CountAsync(e => e.StudentId == s.Pupils[0] && e.Status == EnrollmentStatus.Enrolled));
        Assert.Equal(4, await db.GradeRecords.CountAsync(g => g.StudentId == s.Pupils[0]));
        Assert.All(await db.CourseSections.AsNoTracking().Where(x => x.ClassGroupId == classId).ToListAsync(), x => Assert.Equal(2, x.CurrentEnrollment));
        Assert.Single(await m.Send(new GetUnplacedPupilsQuery(classId)));

        // Enrolled in both semesters, but "my subjects" lists show the current semester only, once per subject.
        var mine = await m.Send(new SMS.Application.Features.StudentPortal.Queries.GetStudentEnrollmentsQuery(s.Pupils[0], null));
        Assert.Equal(2, mine.Count);
        Assert.Equal(2, (await m.Send(new SMS.Application.Features.Attendance.GetStudentAttendanceQuery(s.Pupils[0]))).Count);

        // Placing again changes nothing.
        Assert.Equal(new PlacementResultDto(0, 0, 1), await m.Send(new PlacePupilsCommand(classId, new() { s.Pupils[0] })));
        Assert.Equal(4, await db.Enrollments.CountAsync(e => e.StudentId == s.Pupils[0]));

        var detail = await m.Send(new GetClassGroupQuery(classId));
        Assert.Equal("Grade 7 A", detail.Class.DisplayName);
        Assert.Equal("Meron Bekele", detail.Class.HomeroomTeacherName);
        Assert.Equal(2, detail.Pupils.Count);
        Assert.Equal(2, detail.Subjects.Count);
        Assert.All(detail.Subjects, x => Assert.Equal(2, x.SectionIds.Count));
    }

    [Fact]
    public async Task Placement_RefusesTheWrongGrade_AFullClass_AndADuplicateClassName()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", null, "Room 7A", capacity: 2);
        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);

        var wrong = await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new PlacePupilsCommand(classId, new() { s.Grade8Pupil })));
        Assert.Contains("promotion", wrong.Message);
        var full = await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new PlacePupilsCommand(classId, s.Pupils.ToList())));
        Assert.Contains("room for 2", full.Message);
        Assert.False(await scope.ServiceProvider.GetRequiredService<SMSDbContext>().ClassGroupMembers.AnyAsync());

        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new CreateClassGroupCommand(s.YearId, s.Grade7Id, "a", "", 30, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new CreateClassGroupCommand(s.YearId, s.Grade7Id, "B", "Room 7A", 30, null))); // room taken
    }

    [Fact]
    public async Task MovingAPupil_ToAnotherClass_TakesTheirMarksAlong()
    {
        using var s = await SchoolAsync();
        var classA = await CreateClassAsync(s, "A", s.TeacherA, "Room 7A");
        var classB = await CreateClassAsync(s, "B", s.TeacherB, "Room 7B");
        var hana = s.Pupils[0];

        using (var scope = s.H.NewScope())
        {
            await s.Mediator(scope).Send(new PlacePupilsCommand(classA, new() { hana }));
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var mathA = await db.CourseSections.FirstAsync(x => x.ClassGroupId == classA && x.CourseId == s.MathCourseId && x.SemesterId == s.FirstSemesterId);
            var record = await db.GradeRecords.FirstAsync(g => g.StudentId == hana && g.CourseSectionId == mathA.Id);
            record.UpdateScores(30m, 45m);
            await db.SaveChangesAsync();
        }

        using (var scope = s.H.NewScope())
            Assert.Equal(new PlacementResultDto(0, 1, 0), await s.Mediator(scope).Send(new PlacePupilsCommand(classB, new() { hana })));

        using (var scope = s.H.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var mathB = await db.CourseSections.FirstAsync(x => x.ClassGroupId == classB && x.CourseId == s.MathCourseId && x.SemesterId == s.FirstSemesterId);
            var record = await db.GradeRecords.SingleAsync(g => g.StudentId == hana && g.CourseSectionId == mathB.Id);
            Assert.Equal(75m, record.FinalScore); // the marks moved with her
            Assert.Equal(4, await db.Enrollments.CountAsync(e => e.StudentId == hana)); // moved, not duplicated
            Assert.All(await db.CourseSections.Where(x => x.ClassGroupId == classA).ToListAsync(), x => Assert.Equal(0, x.CurrentEnrollment));
            Assert.All(await db.CourseSections.Where(x => x.ClassGroupId == classB).ToListAsync(), x => Assert.Equal(1, x.CurrentEnrollment));

            var places = await db.ClassGroupMembers.Where(x => x.StudentId == hana).ToListAsync();
            Assert.Equal(2, places.Count);
            Assert.Equal(classB, places.Single(x => x.LeftOn == null).ClassGroupId);
            Assert.Equal("Moved to Grade 7 B", places.Single(x => x.LeftOn != null).LeaveReason);
        }

        // Back again: the earlier enrolments are reused, still one per subject class.
        using (var scope = s.H.NewScope())
        {
            await s.Mediator(scope).Send(new PlacePupilsCommand(classA, new() { hana }));
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            Assert.Equal(4, await db.Enrollments.CountAsync(e => e.StudentId == hana && e.Status == EnrollmentStatus.Enrolled));
            Assert.Equal(1, await db.ClassGroupMembers.CountAsync(x => x.StudentId == hana && x.LeftOn == null));
        }
    }

    [Fact]
    public async Task RemovingAPupil_WithdrawsThemFromTheClassSubjects()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", null, "Room 7A");
        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);
        await m.Send(new PlacePupilsCommand(classId, new() { s.Pupils[0] }));
        await m.Send(new RemovePupilFromClassCommand(classId, s.Pupils[0], "Left the school"));

        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.All(await db.Enrollments.Where(e => e.StudentId == s.Pupils[0]).ToListAsync(), e => Assert.Equal(EnrollmentStatus.Withdrawn, e.Status));
        Assert.Equal(3, (await m.Send(new GetUnplacedPupilsQuery(classId))).Count);
        Assert.False((await m.Send(new GetPupilClassQuery(s.Pupils[0]))).IsPlaced);
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new DeleteClassGroupCommand(classId))); // it had pupils
    }

    [Fact]
    public async Task AnEmptyClass_CanBeDeleted_WithItsSubjectClasses()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", null, "Room 7A");
        using var scope = s.H.NewScope();
        await s.Mediator(scope).Send(new DeleteClassGroupCommand(classId));
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.False(await db.ClassGroups.AnyAsync());
        Assert.False(await db.CourseSections.AnyAsync());
    }

    // ---------- Curriculum changes ----------

    [Fact]
    public async Task ANewSubject_ReachesRunningClasses_AndASubjectInUseCannotBeRemoved()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", null, "Room 7A");
        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        await m.Send(new PlacePupilsCommand(classId, new() { s.Pupils[0] }));

        var science = await m.Send(new AddGradeSubjectCommand(s.Grade7Id, "GSCI", "General Science", 4));
        Assert.Equal(2, await db.CourseSections.CountAsync(x => x.ClassGroupId == classId && x.CourseId == science.CourseId));
        Assert.Equal(2, await db.Enrollments.CountAsync(e => e.StudentId == s.Pupils[0] && e.CourseSection.CourseId == science.CourseId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new AddGradeSubjectCommand(s.Grade7Id, "GSCI", "Again", 4)));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new RemoveGradeSubjectCommand(science.Id)));
        Assert.Contains("cannot be removed", ex.Message);

        // A Grade 8 subject nobody takes yet can be removed.
        var art = await m.Send(new AddGradeSubjectCommand(s.Grade8Id, "ART", "Art", 1));
        await m.Send(new RemoveGradeSubjectCommand(art.Id));
        Assert.DoesNotContain((await m.Send(new GetGradeLevelsQuery())).Single(g => g.GradeOrder == 8).Subjects, x => x.Id == art.Id);
        var grade7 = (await m.Send(new GetGradeLevelsQuery())).Single(g => g.GradeOrder == 7);
        Assert.Equal(3, grade7.Subjects.Count);
        Assert.Equal(1, grade7.ClassCount);
        Assert.Equal(3, grade7.PupilCount);
    }

    // ---------- Timetable ----------

    [Fact]
    public async Task Timetable_RefusesATeacherInTwoClassesAtOnce_AndAClassWithTwoSubjectsAtOnce()
    {
        using var s = await SchoolAsync();
        var classA = await CreateClassAsync(s, "A", null, "Room 7A");
        var classB = await CreateClassAsync(s, "B", null, "Room 7B");
        using var scope = s.H.NewScope();
        var m = s.Mediator(scope);
        var mon = ScheduleDays.Monday | ScheduleDays.Wednesday;
        TimeOnly t(int h, int min) => new(h, min);

        await m.Send(new UpdateSubjectClassCommand(classA, s.MathCourseId, s.TeacherA, mon, t(8, 0), t(8, 40)));
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.All(await db.CourseSections.Where(x => x.ClassGroupId == classA && x.CourseId == s.MathCourseId).ToListAsync(), x =>
        {
            Assert.Equal(s.TeacherA, x.InstructorId);
            Assert.Equal(mon, x.ScheduleDays);
        });

        var teacher = await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new UpdateSubjectClassCommand(classB, s.MathCourseId, s.TeacherA, ScheduleDays.Monday, t(8, 20), t(9, 0))));
        Assert.Contains("this teacher already teaches", teacher.Message);
        var own = await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new UpdateSubjectClassCommand(classA, s.EnglishCourseId, s.TeacherB, ScheduleDays.Wednesday, t(8, 30), t(9, 10))));
        Assert.Contains("Grade 7 A already has Mathematics", own.Message);

        // A different time is fine, and a teacher without a timetable never clashes.
        await m.Send(new UpdateSubjectClassCommand(classB, s.MathCourseId, s.TeacherA, ScheduleDays.Monday, t(9, 0), t(9, 40)));
        await m.Send(new UpdateSubjectClassCommand(classA, s.EnglishCourseId, s.TeacherA, ScheduleDays.None, t(8, 0), t(8, 40)));

        // The teacher's lists show the current semester only: 3 subject classes, not 6, so marks go to the right semester.
        var mine = await m.Send(new SMS.Application.Features.FacultyPortal.Queries.GetAssignedSectionsQuery(s.TeacherA));
        Assert.Equal(3, mine.Count);
        Assert.Equal(3, (await m.Send(new SMS.Application.Features.FacultyPortal.Queries.GetFacultyDashboardQuery(s.TeacherA))).AssignedSectionsCount);

        // Only teachers can be given a subject or a class.
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new UpdateSubjectClassCommand(classA, s.EnglishCourseId, s.GuardianUserId, ScheduleDays.None, t(8, 0), t(8, 40))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new UpdateClassGroupCommand(classB, "Room 7B", 40, s.GuardianUserId)));
    }

    [Fact]
    public async Task ATeacher_IsHomeroomTeacherOfOneClassAYear()
    {
        using var s = await SchoolAsync();
        await CreateClassAsync(s, "A", s.TeacherA, "Room 7A");
        using var scope = s.H.NewScope();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            s.Mediator(scope).Send(new CreateClassGroupCommand(s.YearId, s.Grade7Id, "B", "Room 7B", 40, s.TeacherA)));
        Assert.Contains("already the homeroom teacher of Grade 7 A", ex.Message);
    }

    // ---------- Daily register ----------

    [Fact]
    public async Task HomeroomTeacher_TakesTheRegister_AndGuardiansAreToldOfAbsences()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", s.TeacherA, "Room 7A");
        using (var scope = s.H.NewScope())
            await s.Mediator(scope).Send(new PlacePupilsCommand(classId, new() { s.Pupils[0], s.Pupils[1] }));

        var hana = s.Pupils[0];
        s.User.SignInAs(s.TeacherA, "Teacher");
        using (var scope = s.H.NewScope())
        {
            var m = s.Mediator(scope);
            var mine = Assert.Single(await m.Send(new GetHomeroomClassesQuery()));
            Assert.False(mine.TakenToday);

            var sheet = await m.Send(new GetDailyRegisterQuery(classId, Today));
            Assert.True(sheet.CanEdit);
            Assert.Equal(2, sheet.Pupils.Count);
            Assert.All(sheet.Pupils, p => Assert.Null(p.Status));

            await m.Send(new SaveDailyRegisterCommand(classId, Today, new() { new(hana, AttendanceStatus.Absent, null), new(s.Pupils[1], AttendanceStatus.Present, null) }));
            await m.Send(new SaveDailyRegisterCommand(classId, Today, new() { new(hana, AttendanceStatus.Absent, "sick") })); // re-mark: no second notice
            await m.Send(new SaveDailyRegisterCommand(classId, Today.AddDays(-1), new() { new(hana, AttendanceStatus.Late, null) }));
            Assert.True(Assert.Single(await m.Send(new GetHomeroomClassesQuery())).TakenToday);

            // A pupil not in the class is refused.
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                m.Send(new SaveDailyRegisterCommand(classId, Today, new() { new(s.Pupils[2], AttendanceStatus.Present, null) })));
        }

        using (var scope = s.H.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            Assert.Single(await db.Notifications.Where(n => n.UserId == s.GuardianUserId && n.Title == "Absent from school").ToListAsync());
            var hanaUser = await db.Students.Where(x => x.Id == hana).Select(x => x.UserId).SingleAsync();
            Assert.Single(await db.Notifications.Where(n => n.UserId == hanaUser && n.Title == "Marked absent").ToListAsync());
            Assert.Equal(3, await db.DailyAttendanceRecords.CountAsync());

            var status = await s.Mediator(scope).Send(new GetPupilClassQuery(hana));
            Assert.True(status.IsPlaced);
            Assert.Equal("Grade 7 A", status.Class!.DisplayName);
            Assert.Equal("Meron Bekele", status.Class.HomeroomTeacherName);
            Assert.Equal(2, status.Class.Attendance.DaysRecorded);
            Assert.Equal(1, status.Class.Attendance.Absent);
            Assert.Equal(1, status.Class.Attendance.Late);
            Assert.Equal(50.0, status.Class.Attendance.AttendancePercentage);
            Assert.Equal(Today, Assert.Single(status.Class.Attendance.RecentAbsences));
        }
    }

    [Fact]
    public async Task OnlyTheHomeroomTeacher_TakesTheRegister_LeadersMayOnlyLook()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", s.TeacherA, "Room 7A");
        using (var scope = s.H.NewScope())
            await s.Mediator(scope).Send(new PlacePupilsCommand(classId, new() { s.Pupils[0] }));
        var marks = new List<DailyMarkDto> { new(s.Pupils[0], AttendanceStatus.Present, null) };

        s.User.SignInAs(s.TeacherB, "Teacher");
        using (var scope = s.H.NewScope())
        {
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Mediator(scope).Send(new GetDailyRegisterQuery(classId, Today)));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Mediator(scope).Send(new SaveDailyRegisterCommand(classId, Today, marks)));
            Assert.Empty(await s.Mediator(scope).Send(new GetHomeroomClassesQuery()));
        }

        s.User.SignInAs(Guid.NewGuid(), "Dean");
        using (var scope = s.H.NewScope())
        {
            Assert.False((await s.Mediator(scope).Send(new GetDailyRegisterQuery(classId, Today))).CanEdit);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Mediator(scope).Send(new SaveDailyRegisterCommand(classId, Today, marks)));
        }

        // Outside the school year is refused even for the homeroom teacher.
        s.User.SignInAs(s.TeacherA, "Teacher");
        using (var scope = s.H.NewScope())
            await Assert.ThrowsAsync<InvalidOperationException>(() => s.Mediator(scope).Send(new SaveDailyRegisterCommand(classId, Today.AddDays(-400), marks)));
    }

    [Fact]
    public async Task InASchool_ASubjectTeachersAbsenceMark_AlsoReachesTheGuardian()
    {
        using var s = await SchoolAsync();
        var classId = await CreateClassAsync(s, "A", null, "Room 7A");
        Guid sectionId;
        using (var scope = s.H.NewScope())
        {
            var m = s.Mediator(scope);
            await m.Send(new PlacePupilsCommand(classId, new() { s.Pupils[0] }));
            await m.Send(new UpdateSubjectClassCommand(classId, s.MathCourseId, s.TeacherA, ScheduleDays.None, new(8, 0), new(8, 40)));
            sectionId = await scope.ServiceProvider.GetRequiredService<SMSDbContext>().CourseSections
                .Where(x => x.ClassGroupId == classId && x.CourseId == s.MathCourseId && x.SemesterId == s.FirstSemesterId).Select(x => x.Id).SingleAsync();
        }

        s.User.SignInAs(s.TeacherA, "Teacher");
        using (var scope = s.H.NewScope())
        {
            await s.Mediator(scope).Send(new SaveAttendanceCommand(s.TeacherA, sectionId, Today, new() { new(s.Pupils[0], AttendanceStatus.Absent, null) }));
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var notice = Assert.Single(await db.Notifications.Where(n => n.UserId == s.GuardianUserId).ToListAsync());
            Assert.Equal("Absent from a lesson", notice.Title);
            Assert.Contains("Hana was marked absent from Mathematics", notice.Message);
        }
    }
}
