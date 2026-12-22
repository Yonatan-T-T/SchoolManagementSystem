using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Classes;
using SMS.Application.Features.Documents;
using SMS.Application.Features.FacultyPortal.Commands;
using SMS.Application.Features.Institution;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.SchoolResults;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

/// <summary>K-12 phase C: marks made of assessments, semester results, report cards, mark changes and promotion.</summary>
public class SchoolResultsTests
{
    private sealed class SwitchableUser : ICurrentUserService
    {
        private string[] _roles = { "Registrar" };
        public Guid? UserId { get; private set; } = Guid.NewGuid();
        public Guid? StudentId { get; private set; }
        public void SignInAs(Guid? userId, params string[] roles) { UserId = userId; _roles = roles; StudentId = null; }
        public void SignInAsPupil(Guid userId, Guid studentId) { UserId = userId; _roles = new[] { "Student" }; StudentId = studentId; }
        public string? Email => null;
        public string? Role => _roles.FirstOrDefault();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "tests";
        public IReadOnlyList<string> Roles => _roles;
        public bool IsAuthenticated => UserId.HasValue;
        public bool IsInRole(string role) => _roles.Contains(role, StringComparer.OrdinalIgnoreCase);
        public Guid? FacultyId => null;
        public Guid? DepartmentId => null;
    }

    /// <summary>
    /// A school with Grades 7 and 8, a running year, Grade 7 Mathematics and English, class 7A (homeroom Meron, who also teaches
    /// Mathematics; Selam teaches English), three Grade 7 pupils placed in 7A, a guardian for the first pupil and a principal.
    /// </summary>
    private sealed record School(
        TestHarness H, SwitchableUser User, Guid YearId, Guid Sem1, Guid Sem2, Guid Grade7Id, Guid Grade8Id, Guid MathCourseId, Guid EnglishCourseId,
        Guid ClassId, Guid Homeroom, Guid EnglishTeacher, Guid Principal, List<Guid> Pupils, List<Guid> PupilUsers, Guid GuardianUserId) : IDisposable
    {
        public void Dispose() => H.Dispose();

        public async Task<T> As<T>(Guid userId, string role, IRequest<T> request)
        {
            User.SignInAs(userId, role);
            using var scope = H.NewScope();
            return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
        }

        public async Task<T> Db<T>(Func<SMSDbContext, Task<T>> f)
        {
            using var scope = H.NewScope();
            return await f(scope.ServiceProvider.GetRequiredService<SMSDbContext>());
        }

        public Task<Guid> SectionAsync(Guid courseId, Guid semesterId, Guid? classId = null) =>
            Db(db => db.CourseSections.Where(x => x.ClassGroupId == (classId ?? ClassId) && x.CourseId == courseId && x.SemesterId == semesterId).Select(x => x.Id).FirstAsync());
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly Guid Office = Guid.NewGuid();

    private static async Task<User> AddUserAsync(SMSDbContext db, string email, string first, string last, Role role)
    {
        var user = new User(email, "not-a-real-hash", first, last);
        db.Users.Add(user);
        db.UserRoles.Add(new UserRole(user.Id, role.Id));
        await db.SaveChangesAsync();
        return user;
    }

    private static async Task<School> SchoolAsync(InstitutionMode mode = InstitutionMode.K12, int lowGrade = 7, int highGrade = 8, int classGrade = 7, int pupils = 3)
    {
        var user = new SwitchableUser();
        var h = new TestHarness(services =>
        {
            services.Configure<InstitutionOptions>(o => o.Mode = mode);
            services.AddSingleton<ICurrentUserService>(user);
        });
        if (mode != InstitutionMode.K12)
            return new School(h, user, default, default, default, default, default, default, default, default, default, default, default, new(), new(), default);

        user.SignInAs(Office, "Registrar");
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();

        await m.Send(new SetUpGradesCommand(lowGrade, highGrade));
        var yearId = await m.Send(new SetUpSchoolYearCommand("2026/27", Today.AddDays(-30), Today.AddDays(60), Today.AddDays(70), Today.AddDays(200), MakeCurrent: true));
        var semesters = await db.Semesters.Where(s => s.AcademicCalendarYearId == yearId).OrderBy(s => s.StartDate).ToListAsync();
        var grade = await db.Programs.FirstAsync(p => p.GradeOrder == classGrade);
        var next = await db.Programs.Where(p => p.GradeOrder > classGrade).OrderBy(p => p.GradeOrder).FirstOrDefaultAsync();
        var math = await m.Send(new AddGradeSubjectCommand(grade.Id, "MATH", "Mathematics", 5));
        var english = await m.Send(new AddGradeSubjectCommand(grade.Id, "ENG", "English", 4));

        var teacherRole = new Role(UserRoleType.Teacher, "Teacher");
        var studentRole = new Role(UserRoleType.Student, "Student");
        var guardianRole = new Role(UserRoleType.Guardian, "Guardian");
        var deanRole = new Role(UserRoleType.Dean, "Dean");
        db.Roles.AddRange(teacherRole, studentRole, guardianRole, deanRole);
        await db.SaveChangesAsync();
        var homeroom = await AddUserAsync(db, "meron@school.test", "Meron", "Bekele", teacherRole);
        var englishTeacher = await AddUserAsync(db, "selam@school.test", "Selam", "Getachew", teacherRole);
        var principal = await AddUserAsync(db, "dawit@school.test", "Dawit", "Haile", deanRole);

        var ids = new List<Guid>();
        var userIds = new List<Guid>();
        foreach (var (first, n) in new[] { ("Hana", 1), ("Abel", 2), ("Liya", 3), ("Kidus", 4) }.Take(pupils))
        {
            var u = await AddUserAsync(db, $"{first.ToLowerInvariant()}@school.test", first, "Pupil", studentRole);
            var s = new Student(u.Id, $"STU-{n}", grade.Id, Today.AddYears(-1));
            db.Students.Add(s);
            ids.Add(s.Id);
            userIds.Add(u.Id);
        }
        var guardian = await AddUserAsync(db, "tesfaye@school.test", "Tesfaye", "Alemu", guardianRole);
        db.GuardianLinks.Add(new GuardianLink(guardian.Id, ids[0], "Father", guardian.Id));
        await db.SaveChangesAsync();

        var classId = await m.Send(new CreateClassGroupCommand(yearId, grade.Id, "A", "Room 1", 40, homeroom.Id));
        var t = (int hh, int mm) => new TimeOnly(hh, mm);
        await m.Send(new UpdateSubjectClassCommand(classId, math.CourseId, homeroom.Id, ScheduleDays.Monday, t(8, 0), t(8, 40)));
        await m.Send(new UpdateSubjectClassCommand(classId, english.CourseId, englishTeacher.Id, ScheduleDays.Tuesday, t(8, 0), t(8, 40)));
        await m.Send(new PlacePupilsCommand(classId, ids.ToList()));

        return new School(h, user, yearId, semesters[0].Id, semesters[1].Id, grade.Id, next?.Id ?? default, math.CourseId, english.CourseId,
            classId, homeroom.Id, englishTeacher.Id, principal.Id, ids, userIds, guardian.Id);
    }

    /// <summary>Enters each pupil's marks for a subject on the default template (Tests 20, Assignments 10, Mid 20, Final 50) and submits them.</summary>
    private static async Task MarkAndSubmitAsync(School s, Guid teacher, Guid courseId, Guid semesterId, params decimal[] totals)
    {
        var section = await s.SectionAsync(courseId, semesterId);
        var sheet = await s.As(teacher, "Teacher", new GetMarksheetQuery(section));
        var marks = new List<MarkInput>();
        foreach (var (pupil, total) in sheet.Pupils.OrderBy(p => s.Pupils.IndexOf(p.StudentId)).Zip(totals))
        {
            // Spread the total over the assessments in proportion (the sum is exact).
            var parts = sheet.Components.Select(c => Math.Round(total * c.MaxScore / 100m, 2)).ToList();
            parts[^1] += total - parts.Sum();
            marks.AddRange(sheet.Components.Zip(parts).Select(x => new MarkInput(pupil.GradeRecordId, x.First.Id, x.Second)));
        }
        await s.As(teacher, "Teacher", new SaveMarksCommand(section, marks, null));
        await s.As(teacher, "Teacher", new SubmitMarksCommand(section));
    }

    private static async Task ApproveSemesterAsync(School s, Guid semesterId)
    {
        await s.As(s.Homeroom, "Teacher", new SaveConductCommand(s.ClassId, semesterId, s.Pupils.Select(p => new ConductInput(p, ConductGrade.B, "Good effort.")).ToList()));
        await s.As(s.Homeroom, "Teacher", new SubmitClassResultsCommand(s.ClassId, semesterId));
        await s.As(s.Principal, "Dean", new ApproveClassResultsCommand(s.ClassId, semesterId));
    }

    // ---------- Gates ----------

    [Fact]
    public async Task AUniversity_RefusesReportCardRequests()
    {
        using var s = await SchoolAsync(InstitutionMode.University);
        using var scope = s.H.NewScope();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();
        Assert.Equal(InstitutionFeature.ReportCards, (await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new GetMarksheetQuery(Guid.NewGuid())))).Feature);
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new ApproveClassResultsCommand(Guid.NewGuid(), Guid.NewGuid())));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new ListReportCardsQuery(Guid.NewGuid())));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new ApprovePromotionCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task ASchool_RefusesUniversityGradeEntryAndPublishing()
    {
        using var s = await SchoolAsync();
        using var scope = s.H.NewScope();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();
        Assert.Equal(InstitutionFeature.LetterGrades, (await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new UpdateStudentGradeCommand(s.Homeroom, Guid.NewGuid(), 30, 50)))).Feature);
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new SubmitSectionGradesCommand(s.Homeroom, Guid.NewGuid())));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => m.Send(new PublishSemesterGradesCommand(s.Sem1, Office)));
    }

    // ---------- Marks ----------

    [Fact]
    public async Task Marks_UseTheTemplate_AddUpToTheSubjectMark_AndLockOnSubmit()
    {
        using var s = await SchoolAsync();
        var section = await s.SectionAsync(s.MathCourseId, s.Sem1);

        // Another teacher cannot open the subject; the homeroom teacher of the class may look.
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.As(s.EnglishTeacher, "Teacher", new GetMarksheetQuery(section)));
        var sheet = await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section));
        Assert.Equal(new[] { "Tests", "Assignments", "Mid-semester exam", "Final exam" }, sheet.Components.Select(c => c.Name));
        Assert.Equal(100m, sheet.Components.Sum(c => c.MaxScore));
        Assert.True(sheet.CanEdit);
        Assert.True(sheet.CanChangeAssessments);
        Assert.Equal(3, sheet.Pupils.Count);

        // The teacher may change the assessments before any mark, as long as they add up to 100.
        await Assert.ThrowsAsync<ValidationException>(() => s.As(s.Homeroom, "Teacher",
            new SetAssessmentsCommand(section, new() { new("Tests", 30), new("Final exam", 60) })));
        var plan = await s.As(s.Homeroom, "Teacher", new SetAssessmentsCommand(section, new() { new("Tests", 30), new("Project", 20), new("Final exam", 50) }));
        Assert.Equal(3, plan.Count);

        var hana = sheet.Pupils.First(p => p.StudentId == s.Pupils[0]).GradeRecordId;
        var tooHigh = await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher",
            new SaveMarksCommand(section, new() { new(hana, plan[0].Id, 31) }, null)));
        Assert.Contains("out of 30", tooHigh.Message);
        await s.As(s.Homeroom, "Teacher", new SaveMarksCommand(section, new() { new(hana, plan[0].Id, 25), new(hana, plan[1].Id, 15), new(hana, plan[2].Id, 40.5m) }, null));

        sheet = await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section));
        var row = sheet.Pupils.First(p => p.GradeRecordId == hana);
        Assert.Equal(80.5m, row.Total);
        Assert.True(row.IsComplete);
        Assert.False(sheet.CanChangeAssessments); // marks exist now
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SetAssessmentsCommand(section, new() { new("Final exam", 100) })));
        var record = await s.Db(db => db.GradeRecords.AsNoTracking().FirstAsync(g => g.Id == hana));
        Assert.Equal(80.5m, record.FinalScore);
        Assert.Equal("", record.FinalLetterGrade); // no letter grades or GPA points in a school
        Assert.Equal(0m, record.GradePoints);

        // Submitting needs every mark (0 for a missed assessment).
        var incomplete = await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SubmitMarksCommand(section)));
        Assert.Contains("Abel", incomplete.Message);
        var others = sheet.Pupils.Where(p => p.GradeRecordId != hana).SelectMany(p => plan.Select(c => new MarkInput(p.GradeRecordId, c.Id, 0))).ToList();
        await s.As(s.Homeroom, "Teacher", new SaveMarksCommand(section, others, null));
        Assert.Equal(3, await s.As(s.Homeroom, "Teacher", new SubmitMarksCommand(section)));

        sheet = await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section));
        Assert.True(sheet.IsSubmitted);
        Assert.False(sheet.CanEdit);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SaveMarksCommand(section, new() { new(hana, plan[0].Id, 20) }, null)));
    }

    [Fact]
    public async Task APupilWhoMovesClass_KeepsTheirMarks()
    {
        using var s = await SchoolAsync();
        var section = await s.SectionAsync(s.MathCourseId, s.Sem1);
        var sheet = await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section));
        var hana = sheet.Pupils.First(p => p.StudentId == s.Pupils[0]);
        await s.As(s.Homeroom, "Teacher", new SaveMarksCommand(section, new() { new(hana.GradeRecordId, sheet.Components[0].Id, 18), new(hana.GradeRecordId, sheet.Components[3].Id, 41) }, null));

        var classB = await s.As(Office, "Registrar", new CreateClassGroupCommand(s.YearId, s.Grade7Id, "B", "Room 2", 40, null));
        await s.As(Office, "Registrar", new UpdateSubjectClassCommand(classB, s.MathCourseId, s.EnglishTeacher, ScheduleDays.Wednesday, new TimeOnly(9, 0), new TimeOnly(9, 40)));
        await s.As(Office, "Registrar", new PlacePupilsCommand(classB, new() { s.Pupils[0] }));

        var newSection = await s.SectionAsync(s.MathCourseId, s.Sem1, classB);
        var moved = Assert.Single((await s.As(s.EnglishTeacher, "Teacher", new GetMarksheetQuery(newSection))).Pupils);
        Assert.Equal(hana.GradeRecordId, moved.GradeRecordId);
        Assert.Equal(59m, moved.Total);
        Assert.Equal(2, moved.Scores.Count);
        Assert.DoesNotContain((await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section))).Pupils, p => p.StudentId == s.Pupils[0]);
    }

    // ---------- Semester results and report cards ----------

    [Fact]
    public async Task SemesterResults_AverageRankAndAbsence_ApprovedByThePrincipal_WithoutTouchingGpa()
    {
        using var s = await SchoolAsync();
        // Hana and Abel tie on average (80), Liya is third: ranks 1, 1, 3.
        await MarkAndSubmitAsync(s, s.Homeroom, s.MathCourseId, s.Sem1, 90, 70, 60);
        await s.As(s.Homeroom, "Teacher", new SaveDailyRegisterCommand(s.ClassId, Today, new() { new(s.Pupils[0], AttendanceStatus.Absent, null) }));
        await s.As(s.Homeroom, "Teacher", new SaveDailyRegisterCommand(s.ClassId, Today.AddDays(-1), new() { new(s.Pupils[0], AttendanceStatus.Absent, null) }));

        var semesters = await s.As(s.Homeroom, "Teacher", new GetResultSemestersQuery(s.ClassId));
        Assert.Equal(new[] { s.Sem1, s.Sem2 }, semesters.Select(x => x.Id));
        Assert.All(semesters, x => Assert.Equal(ResultSheetStatus.Draft, x.Status));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.As(s.EnglishTeacher, "Teacher", new GetResultSemestersQuery(s.ClassId)));
        var results = await s.As(s.Homeroom, "Teacher", new GetClassResultsQuery(s.ClassId, s.Sem1));
        Assert.True(results.CanEdit);
        Assert.Contains(results.Missing, m => m.Contains("English") && m.Contains("Selam"));
        Assert.Contains(results.Missing, m => m.Contains("Conduct"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SubmitClassResultsCommand(s.ClassId, s.Sem1)));
        // Only the homeroom teacher gives conduct.
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.As(s.EnglishTeacher, "Teacher",
            new SaveConductCommand(s.ClassId, s.Sem1, new() { new(s.Pupils[0], ConductGrade.A, null) })));

        await MarkAndSubmitAsync(s, s.EnglishTeacher, s.EnglishCourseId, s.Sem1, 70, 90, 60);
        await s.As(s.Homeroom, "Teacher", new SaveConductCommand(s.ClassId, s.Sem1, s.Pupils.Select(p => new ConductInput(p, ConductGrade.A, "Keep it up.")).ToList()));
        // The principal cannot approve before the homeroom teacher sends the results.
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Principal, "Dean", new ApproveClassResultsCommand(s.ClassId, s.Sem1)));
        await s.As(s.Homeroom, "Teacher", new SubmitClassResultsCommand(s.ClassId, s.Sem1));
        Assert.Single(await s.As(s.Principal, "Dean", new GetPendingResultSheetsQuery()));
        // A teacher cannot approve; the principal sends it back once, then approves.
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.As(s.Homeroom, "Teacher", new ApproveClassResultsCommand(s.ClassId, s.Sem1)));
        await s.As(s.Principal, "Dean", new ReturnClassResultsCommand(s.ClassId, s.Sem1, "Please check Liya's comment."));
        Assert.Equal("Please check Liya's comment.", (await s.As(s.Homeroom, "Teacher", new GetClassResultsQuery(s.ClassId, s.Sem1))).ReturnNote);
        await s.As(s.Homeroom, "Teacher", new SubmitClassResultsCommand(s.ClassId, s.Sem1));
        Assert.Equal(3, await s.As(s.Principal, "Dean", new ApproveClassResultsCommand(s.ClassId, s.Sem1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Principal, "Dean", new ApproveClassResultsCommand(s.ClassId, s.Sem1)));

        Assert.Equal(ResultSheetStatus.Approved, (await s.As(s.Homeroom, "Teacher", new GetResultSemestersQuery(s.ClassId)))[0].Status);
        var terms = await s.Db(db => db.TermResults.AsNoTracking().Where(r => r.SemesterId == s.Sem1).ToListAsync());
        var hana = terms.First(t => t.StudentId == s.Pupils[0]);
        Assert.Equal(80m, hana.Average);
        Assert.Equal(1, hana.Rank);
        Assert.Equal(1, terms.First(t => t.StudentId == s.Pupils[1]).Rank);
        Assert.Equal(3, terms.First(t => t.StudentId == s.Pupils[2]).Rank);
        Assert.Equal(3, hana.RankedOutOf);
        Assert.Equal(2, hana.DaysAbsent);
        Assert.All(terms, t => Assert.NotNull(t.ApprovedAtUtc));

        // The marks are posted, but no GPA, credits or standing were worked out for the pupils.
        var pupils = await s.Db(db => db.Students.AsNoTracking().Where(x => s.Pupils.Contains(x.Id)).ToListAsync());
        Assert.All(pupils, p => { Assert.Equal(0m, p.CumulativeGpa); Assert.Equal(0, p.TotalCreditsEarned); Assert.Equal(AcademicStanding.GoodStanding, p.AcademicStanding); });
        Assert.True(await s.Db(db => db.GradeRecords.Where(g => s.Pupils.Contains(g.StudentId) && g.CourseSection.SemesterId == s.Sem1).AllAsync(g => g.ApprovedByRegistrarAtUtc != null)));
        Assert.True(await s.Db(db => db.Notifications.AnyAsync(n => n.UserId == s.GuardianUserId && n.Title == "Report card ready")));
        // The pupil's marks view lists the semester once, with both subjects.
        var marks = await s.As(Office, "Registrar", new SMS.Application.Features.StudentPortal.Queries.GetStudentGradesQuery(s.Pupils[0]));
        Assert.Equal(new[] { 2 }, marks.Semesters.Select(x => x.Courses.Count));
        // In a school a subject is passed at the pass mark (50), not by grade points: Hana 90 and 70 both pass; Liya's 60s too.
        Assert.All(marks.Semesters[0].Courses, c => Assert.True(c.IsPassed));

        // School figures count a pass at the pass mark too, not by grade points (which a school never has).
        var report = await s.As(Office, "Registrar", new SMS.Application.Features.Reports.RunReportQuery("grades", s.Sem1));
        Assert.Contains("Pass rate", report.Columns);
        Assert.DoesNotContain("F", report.Columns);
        Assert.All(report.Rows, r => Assert.Equal("100%", r[report.Columns.IndexOf("Pass rate")]));
        var dashboard = await s.As(s.Principal, "Dean", new SMS.Application.Features.ManagementPortal.Queries.GetExecutiveDashboardQuery());
        Assert.Equal(100m, dashboard.OverallPassRate);

        // The guardian sees the report card; it is signed and checkable on the verification page.
        var list = await s.As(s.GuardianUserId, "Guardian", new ListReportCardsQuery(s.Pupils[0]));
        Assert.False(list.IsHeld);
        var card = await s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], Assert.Single(list.Cards).SemesterId));
        Assert.Equal(new[] { "Mathematics", "English" }, card.Subjects.Select(x => x.Title));
        Assert.Equal(90m, card.Subjects[0].Mark);
        Assert.Equal((80m, 1, 3, 2, ConductGrade.A), (card.Average!.Value, card.Rank!.Value, card.RankedOutOf!.Value, card.DaysAbsent, card.Conduct!.Value));
        Assert.Equal("Meron Bekele", card.HomeroomTeacherName);
        Assert.Contains("E.C. / ", card.ApprovedOn);
        Assert.StartsWith("RC-", card.VerificationCode);
        var verified = await s.As(Office, "Registrar", new VerifyDocumentQuery(card.VerificationCode));
        Assert.True(verified.Valid);
        Assert.Equal("ReportCard", verified.Type);
        Assert.Equal("1 of 3", verified.Facts!["rank"]);
        Assert.False(verified.Facts.ContainsKey("marks")); // the marks sign the card but are not shown to a verifier
        // The same card printed again keeps its code.
        Assert.Equal(card.VerificationCode, (await s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], s.Sem1))).VerificationCode);

        // Other families cannot see it; the pupil can see their own.
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[1], s.Sem1)));
        s.User.SignInAsPupil(s.PupilUsers[1], s.Pupils[1]);
        using (var scope = s.H.NewScope())
        {
            var m = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.Equal(80m, (await m.Send(new GetReportCardQuery(s.Pupils[1], s.Sem1))).Average);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => m.Send(new GetReportCardQuery(s.Pupils[0], s.Sem1)));
        }
    }

    [Fact]
    public async Task ReportCard_HeldForUnpaidFees_OnlyWhenTheSchoolTurnsItOn_AndNeverForStaff()
    {
        using var s = await SchoolAsync();
        await MarkAndSubmitAsync(s, s.Homeroom, s.MathCourseId, s.Sem1, 90, 70, 60);
        await MarkAndSubmitAsync(s, s.EnglishTeacher, s.EnglishCourseId, s.Sem1, 70, 90, 60);
        await ApproveSemesterAsync(s, s.Sem1);
        await s.Db(async db => { (await db.Students.FirstAsync(x => x.Id == s.Pupils[0])).SetFinancialHold(true); return await db.SaveChangesAsync(); });

        // Off by default: an unpaid balance blocks nothing.
        Assert.NotNull(await s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], s.Sem1)));

        await s.As(Office, "SuperAdmin", new UpdateInstitutionSettingsCommand(InstitutionMode.K12, null, 7, 50m, true, true, true));
        var list = await s.As(s.GuardianUserId, "Guardian", new ListReportCardsQuery(s.Pupils[0]));
        Assert.True(list.IsHeld);
        var held = await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], s.Sem1)));
        Assert.Contains("held", held.Message);
        Assert.NotNull(await s.As(Office, "Registrar", new GetReportCardQuery(s.Pupils[0], s.Sem1)));
        // The results do not leak another way: no average in the list, and no marks in the marks view, for the family.
        Assert.Null(Assert.Single(list.Cards).Average);
        Assert.Empty((await s.As(s.GuardianUserId, "Guardian", new SMS.Application.Features.StudentPortal.Queries.GetStudentGradesQuery(s.Pupils[0]))).Semesters);
        Assert.Single((await s.As(Office, "Registrar", new SMS.Application.Features.StudentPortal.Queries.GetStudentGradesQuery(s.Pupils[0]))).Semesters);
        Assert.False((await s.As(Office, "Registrar", new ListReportCardsQuery(s.Pupils[0]))).IsHeld); // staff are not held
        // A pupil without a balance is not affected.
        Assert.NotNull(await s.As(s.Principal, "Dean", new GetReportCardQuery(s.Pupils[1], s.Sem1)));

        // Turning rank off hides it from the card.
        await s.As(Office, "SuperAdmin", new UpdateInstitutionSettingsCommand(InstitutionMode.K12, null, 7, 50m, false, false, false));
        var card = await s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], s.Sem1));
        Assert.Null(card.Rank);
        Assert.DoesNotContain("E.C.", card.ApprovedOn);
    }

    [Fact]
    public async Task AMarkChange_AfterApproval_UpdatesTheAverageRankAndReportCardCode()
    {
        using var s = await SchoolAsync();
        await MarkAndSubmitAsync(s, s.Homeroom, s.MathCourseId, s.Sem1, 90, 70, 60);
        await MarkAndSubmitAsync(s, s.EnglishTeacher, s.EnglishCourseId, s.Sem1, 70, 90, 60);
        await ApproveSemesterAsync(s, s.Sem1);
        var before = await s.As(Office, "Registrar", new GetReportCardQuery(s.Pupils[2], s.Sem1));
        Assert.Equal(3, before.Rank);

        var section = await s.SectionAsync(s.MathCourseId, s.Sem1);
        var sheet = await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section));
        var liya = sheet.Pupils.First(p => p.StudentId == s.Pupils[2]);
        var final = sheet.Components.First(c => c.Name == "Final exam");
        // Liya's final exam was 30 of 50; it should have been 50 (Mathematics 60 -> 80, average 60 -> 70).
        Assert.Equal(30m, liya.Scores[final.Id]);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.As(s.EnglishTeacher, "Teacher",
            new RequestMarkChangeCommand(liya.GradeRecordId, new() { new(final.Id, 50) }, null, "Marking error")));
        var requestId = await s.As(s.Homeroom, "Teacher", new RequestMarkChangeCommand(liya.GradeRecordId, new() { new(final.Id, 50) }, null, "Marking error"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher",
            new RequestMarkChangeCommand(liya.GradeRecordId, new() { new(final.Id, 45) }, null, "Again")));
        Assert.True((await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section))).Pupils.First(p => p.StudentId == s.Pupils[2]).HasPendingChange);

        await s.As(s.Principal, "Registrar", new ReviewGradeChangeRequestCommand(requestId, s.Principal, true, "Checked the paper."));
        var after = await s.As(Office, "Registrar", new GetReportCardQuery(s.Pupils[2], s.Sem1));
        Assert.Equal(80m, after.Subjects.First(x => x.Title == "Mathematics").Mark);
        Assert.Equal(70m, after.Average);
        Assert.Equal(3, after.Rank); // 70 is still below the two 80s
        Assert.NotEqual(before.VerificationCode, after.VerificationCode);
        Assert.True(await s.Db(db => db.Notifications.AnyAsync(n => n.UserId == s.Homeroom && n.Title == "Mark change approved" && n.Message.Contains("60 to 80"))));
        var pupil = await s.Db(db => db.Students.AsNoTracking().FirstAsync(x => x.Id == s.Pupils[2]));
        Assert.Equal(0m, pupil.CumulativeGpa);
    }

    [Fact]
    public async Task Kindergarten_UsesDescriptions_WithNoAverageOrRank()
    {
        using var s = await SchoolAsync(lowGrade: -2, highGrade: 1, classGrade: -2, pupils: 2);
        var section = await s.SectionAsync(s.MathCourseId, s.Sem1);
        var sheet = await s.As(s.Homeroom, "Teacher", new GetMarksheetQuery(section));
        Assert.True(sheet.IsKindergarten);
        Assert.Empty(sheet.Components);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SetAssessmentsCommand(section, new() { new("Final exam", 100) })));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SaveMarksCommand(section, new() { new(sheet.Pupils[0].GradeRecordId, Guid.NewGuid(), 5) }, null)));

        foreach (var (course, teacher) in new[] { (s.MathCourseId, s.Homeroom), (s.EnglishCourseId, s.EnglishTeacher) })
        {
            var sec = await s.SectionAsync(course, s.Sem1);
            var rows = (await s.As(teacher, "Teacher", new GetMarksheetQuery(sec))).Pupils;
            await s.As(teacher, "Teacher", new SaveMarksCommand(sec, null, rows.Select(r => new DescriptorInput(r.GradeRecordId, DescriptiveResult.VeryGood)).ToList()));
            await s.As(teacher, "Teacher", new SubmitMarksCommand(sec));
        }
        await ApproveSemesterAsync(s, s.Sem1);
        var card = await s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], s.Sem1));
        Assert.True(card.IsKindergarten);
        Assert.Null(card.Average);
        Assert.Null(card.Rank);
        Assert.All(card.Subjects, x => { Assert.Null(x.Mark); Assert.Equal(DescriptiveResult.VeryGood, x.Descriptor); });
    }

    // ---------- Promotion ----------

    [Fact]
    public async Task Promotion_FollowsThePassMark_TheTeachersReview_AndThePrincipalsApproval()
    {
        using var s = await SchoolAsync();
        // Year averages: Hana 85, Abel exactly 50 (passes), Liya 49 (repeats).
        foreach (var sem in new[] { s.Sem1, s.Sem2 })
        {
            await MarkAndSubmitAsync(s, s.Homeroom, s.MathCourseId, sem, 85, 50, 49);
            await MarkAndSubmitAsync(s, s.EnglishTeacher, s.EnglishCourseId, sem, 85, 50, 49);
        }
        await ApproveSemesterAsync(s, s.Sem1);

        var list = await s.As(s.Homeroom, "Teacher", new GetPromotionListQuery(s.ClassId));
        Assert.Contains(list.Missing, m => m.Contains("Second semester"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher", new SubmitPromotionCommand(s.ClassId)));
        await ApproveSemesterAsync(s, s.Sem2);

        list = await s.As(s.Homeroom, "Teacher", new GetPromotionListQuery(s.ClassId));
        Assert.Empty(list.Missing);
        Assert.Equal("Grade 8", list.NextGradeName);
        var byId = list.Pupils.ToDictionary(p => p.StudentId);
        Assert.Equal((85m, PromotionDecision.Promoted), (byId[s.Pupils[0]].YearAverage!.Value, byId[s.Pupils[0]].Proposed));
        Assert.Equal(PromotionDecision.Promoted, byId[s.Pupils[1]].Proposed);
        Assert.Equal(PromotionDecision.Repeats, byId[s.Pupils[2]].Proposed);

        // Only Grade 12 completes school; the teacher may promote Liya on condition.
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher",
            new SavePromotionDecisionsCommand(s.ClassId, new() { new(s.Pupils[0], PromotionDecision.Completed, null) })));
        await s.As(s.Homeroom, "Teacher", new SavePromotionDecisionsCommand(s.ClassId, new() { new(s.Pupils[2], PromotionDecision.PromotedOnCondition, "Summer maths classes") }));
        await s.As(s.Homeroom, "Teacher", new SubmitPromotionCommand(s.ClassId));
        // Nothing moves before the principal approves.
        Assert.True(await s.Db(db => db.Students.Where(x => s.Pupils.Contains(x.Id)).AllAsync(x => x.ProgramId == s.Grade7Id)));
        Assert.Contains(await s.As(s.Principal, "Dean", new GetPendingResultSheetsQuery()), p => p.Kind == ResultSheetKind.Year);

        var outcome = await s.As(s.Principal, "Dean", new ApprovePromotionCommand(s.ClassId));
        Assert.Equal(new PromotionOutcomeDto(3, 0, 0), outcome);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Principal, "Dean", new ApprovePromotionCommand(s.ClassId)));
        Assert.True(await s.Db(db => db.Students.Where(x => s.Pupils.Contains(x.Id)).AllAsync(x => x.ProgramId == s.Grade8Id)));
        var liya = await s.Db(db => db.YearResults.AsNoTracking().FirstAsync(y => y.StudentId == s.Pupils[2]));
        Assert.Equal((PromotionDecision.Repeats, PromotionDecision.PromotedOnCondition, 49m), (liya.ProposedDecision, liya.Decision, liya.Average!.Value));
        Assert.True(await s.Db(db => db.Notifications.AnyAsync(n => n.UserId == s.GuardianUserId && n.Title == "Year result" && n.Message.Contains("promoted to Grade 8"))));

        // The year result is on the last semester's report card.
        var card = await s.As(s.GuardianUserId, "Guardian", new GetReportCardQuery(s.Pupils[0], s.Sem2));
        Assert.Equal((PromotionDecision.Promoted, "Grade 8"), (card.YearDecision!.Value, card.NextGradeName!));

        // Next year the pupils wait to be placed in a Grade 8 class, not a Grade 7 one.
        var next = await s.As(Office, "Registrar", new SetUpSchoolYearCommand("2027/28", Today.AddDays(230), Today.AddDays(320), Today.AddDays(330), Today.AddDays(450), MakeCurrent: false));
        var g8 = await s.As(Office, "Registrar", new CreateClassGroupCommand(next, s.Grade8Id, "A", "Room 8", 40, null));
        var g7 = await s.As(Office, "Registrar", new CreateClassGroupCommand(next, s.Grade7Id, "A", "Room 7", 40, null));
        Assert.Equal(3, (await s.As(Office, "Registrar", new GetUnplacedPupilsQuery(g8))).Count);
        Assert.Empty(await s.As(Office, "Registrar", new GetUnplacedPupilsQuery(g7)));
    }

    [Fact]
    public async Task Grade12_CompletesSchool_OrRepeats()
    {
        using var s = await SchoolAsync(lowGrade: 12, highGrade: 12, classGrade: 12, pupils: 2);
        foreach (var sem in new[] { s.Sem1, s.Sem2 })
        {
            await MarkAndSubmitAsync(s, s.Homeroom, s.MathCourseId, sem, 70, 40);
            await MarkAndSubmitAsync(s, s.EnglishTeacher, s.EnglishCourseId, sem, 70, 40);
            await ApproveSemesterAsync(s, sem);
        }
        var list = await s.As(s.Homeroom, "Teacher", new GetPromotionListQuery(s.ClassId));
        Assert.True(list.IsFinalGrade);
        Assert.Equal(new[] { PromotionDecision.Completed, PromotionDecision.Repeats }, s.Pupils.Select(id => list.Pupils.First(p => p.StudentId == id).Proposed));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.As(s.Homeroom, "Teacher",
            new SavePromotionDecisionsCommand(s.ClassId, new() { new(s.Pupils[1], PromotionDecision.Promoted, null) })));
        await s.As(s.Homeroom, "Teacher", new SubmitPromotionCommand(s.ClassId));
        Assert.Equal(new PromotionOutcomeDto(0, 1, 1), await s.As(s.Principal, "Dean", new ApprovePromotionCommand(s.ClassId)));
        var students = await s.Db(db => db.Students.AsNoTracking().Where(x => s.Pupils.Contains(x.Id)).ToDictionaryAsync(x => x.Id));
        Assert.True(students[s.Pupils[0]].IsGraduated);
        Assert.False(students[s.Pupils[1]].IsGraduated);
        Assert.Equal(s.Grade7Id, students[s.Pupils[1]].ProgramId); // Grade7Id holds the class's grade (12) in this school
    }

    // ---------- Ethiopian calendar ----------

    [Theory]
    [InlineData(2026, 7, 7, "Sene 30, 2018 E.C.")]   // the example in the design
    [InlineData(2026, 9, 10, "Pagume 5, 2018 E.C.")]
    [InlineData(2026, 9, 11, "Meskerem 1, 2019 E.C.")]
    [InlineData(2027, 9, 11, "Pagume 6, 2019 E.C.")] // the year before a Gregorian leap year has a 6th Pagume day
    [InlineData(2027, 9, 12, "Meskerem 1, 2020 E.C.")]
    [InlineData(2027, 1, 7, "Tahsas 29, 2019 E.C.")] // Ethiopian Christmas (Genna)
    public void EthiopianCalendar_ConvertsKnownDates(int y, int m, int d, string expected)
    {
        var date = new DateOnly(y, m, d);
        Assert.Equal(expected, EthiopianCalendar.Format(date));
        var (ey, em, ed) = EthiopianCalendar.FromGregorian(date);
        Assert.Equal(date, EthiopianCalendar.ToGregorian(ey, em, ed));
        Assert.Equal($"{expected} / {d} {new DateTime(y, m, d):MMMM} {y}", EthiopianCalendar.FormatBoth(date, true));
    }
}
