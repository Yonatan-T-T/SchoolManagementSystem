using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SMS.Application.Features.Classes;
using SMS.Application.Features.Grades;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Infrastructure.Persistence;

/// <summary>
/// Development demo data for a K-12 install (Institution:Mode = K12): grades KG 1 to Grade 12, a 2026/27 school year
/// with two semesters, the Grade 7 curriculum, class Grade 7 A with its homeroom teacher and subject classes, school staff,
/// one pupil in 7A with her guardian and one pupil not yet placed. Report cards and monthly fees come in later phases
/// (docs/k12-mode-design.md).
/// </summary>
public partial class DatabaseSeeder
{
    private const string K12DemoDomain = "school.test"; // reserved test domain: never a real mailbox

    private static readonly (string Code, string Title, int PeriodsPerWeek)[] Grade7Subjects =
    {
        ("MATH", "Mathematics", 5),
        ("ENG", "English", 5),
        ("AMH", "Amharic", 4),
        ("GSCI", "General Science", 4),
        ("SOC", "Social Studies", 3),
        ("CIT", "Citizenship Education", 2),
        ("IT", "Information Technology", 2),
        ("PE", "Health and Physical Education", 2),
    };

    private async Task SeedK12DemoAsync(CancellationToken ct)
    {
        _logger.LogInformation("Seeding the K-12 demo school...");

        // School-wide department for the grades and their subjects.
        var school = await _context.Departments.FirstOrDefaultAsync(d => d.Code == "GEN", ct);
        if (school == null)
        {
            school = new Department("GEN", "General Education");
            _context.Departments.Add(school);
            await _context.SaveChangesAsync(ct);
        }

        // Grades KG 1 (-2) to Grade 12, each stored as a program.
        var existingGrades = await _context.Programs.Where(p => p.GradeOrder != null).Select(p => p.GradeOrder!.Value).ToListAsync(ct);
        for (int grade = -2; grade <= 12; grade++)
        {
            if (!existingGrades.Contains(grade))
                _context.Programs.Add(Program.CreateGradeLevel(school.Id, grade));
        }
        await _context.SaveChangesAsync(ct);
        var grade7 = await _context.Programs.FirstAsync(p => p.GradeOrder == 7, ct);

        // 2026/27 school year (2019 E.C.), two semesters.
        var year = await _context.AcademicCalendarYears.FirstOrDefaultAsync(y => y.Name == "2026/27", ct);
        if (year == null)
        {
            year = new AcademicCalendarYear("2026/27", new DateOnly(2026, 9, 14), new DateOnly(2027, 7, 2), isActive: true);
            _context.AcademicCalendarYears.Add(year);
            await _context.SaveChangesAsync(ct);
        }
        var first = await GetOrCreateSchoolSemesterAsync(year.Id, "First semester 2026/27", SemesterTerm.FirstSemester,
            new DateOnly(2026, 9, 14), new DateOnly(2027, 1, 29), isCurrent: true, ct);
        await GetOrCreateSchoolSemesterAsync(year.Id, "Second semester 2026/27", SemesterTerm.SecondSemester,
            new DateOnly(2027, 2, 8), new DateOnly(2027, 7, 2), isCurrent: false, ct);

        // Staff. Roles keep their names in the code; the portals show Dean as "Principal" and DepartmentHead as "Vice principal".
        var roles = await _context.Roles.ToDictionaryAsync(r => r.RoleType, ct);
        var principal = await GetOrCreateUserAsync($"dawit.haile@{K12DemoDomain}", "Principal@1234!", "Dawit", "Haile", "+251-911-000101",
            roles[UserRoleType.Dean].Id, ct, roles[UserRoleType.AcademicVP].Id);
        var vicePrincipal = await GetOrCreateUserAsync($"selam.getachew@{K12DemoDomain}", "Vice@1234!", "Selam", "Getachew", "+251-911-000102",
            roles[UserRoleType.DepartmentHead].Id, ct, roles[UserRoleType.Teacher].Id);
        var teacher = await GetOrCreateUserAsync($"meron.bekele@{K12DemoDomain}", "Teacher@1234!", "Meron", "Bekele", "+251-911-000103",
            roles[UserRoleType.Teacher].Id, ct);
        var registrar = await GetOrCreateUserAsync($"yared.mekonnen@{K12DemoDomain}", "Registrar@1234!", "Yared", "Mekonnen", "+251-911-000104",
            roles[UserRoleType.Registrar].Id, ct);
        await GetOrCreateUserAsync($"lidya.assefa@{K12DemoDomain}", "Cashier@1234!", "Lidya", "Assefa", "+251-911-000105",
            roles[UserRoleType.Cashier].Id, ct);
        await GetOrCreateUserAsync($"samuel.girma@{K12DemoDomain}", "Finance@1234!", "Samuel", "Girma", "+251-911-000106",
            roles[UserRoleType.FinanceOfficer].Id, ct, roles[UserRoleType.FinanceDirector].Id);

        school.AssignLeadership(principal.Id, vicePrincipal.Id);
        foreach (var (user, title) in new[] { (teacher, "Teacher"), (vicePrincipal, "Vice principal") })
        {
            if (!await _context.FacultyProfiles.AnyAsync(f => f.UserId == user.Id, ct))
                _context.FacultyProfiles.Add(new FacultyProfile(user.Id, school.Id, title, "Staff room", maxTeachingLoadCredits: 30));
        }
        await _context.SaveChangesAsync(ct);

        // Grade 7 curriculum. Earlier demo databases already have these subjects as courses; they are adopted, not duplicated.
        for (int i = 0; i < Grade7Subjects.Length; i++)
        {
            var (code, title, periods) = Grade7Subjects[i];
            string courseCode = $"{grade7.Code}-{code}";
            var course = await _context.Courses.FirstOrDefaultAsync(c => c.Code == courseCode, ct);
            if (course == null)
            {
                course = new Course(school.Id, courseCode, title, $"{title} for Grade 7.", periods, periods, 0);
                _context.Courses.Add(course);
                await _context.SaveChangesAsync(ct);
            }
            if (!await _context.GradeSubjects.AnyAsync(g => g.CourseId == course.Id, ct))
                _context.GradeSubjects.Add(new GradeSubject(grade7.Id, course.Id, periods, i));
        }
        await _context.SaveChangesAsync(ct);

        // Class Grade 7 A, with Meron Bekele as homeroom teacher. Its subject classes run in both semesters.
        var class7A = await _context.ClassGroups.FirstOrDefaultAsync(c => c.AcademicCalendarYearId == year.Id && c.ProgramId == grade7.Id && c.Name == "A", ct);
        if (class7A == null)
        {
            class7A = new ClassGroup(year.Id, grade7, "A", "Room 7A", 45, teacher.Id);
            _context.ClassGroups.Add(class7A);
            await _context.SaveChangesAsync(ct);
        }
        var sections = await ClassRules.EnsureSubjectClassesAsync(_context, class7A, ct);

        // Timetable: one 40-minute period a day per subject, no teacher double-booked; the same in both semesters.
        var subjectCourses = await _context.GradeSubjects.Where(g => g.ProgramId == grade7.Id).OrderBy(g => g.SortOrder)
            .Select(g => new { g.CourseId, g.PeriodsPerWeek }).ToListAsync(ct);
        for (int i = 0; i < subjectCourses.Count; i++)
        {
            var start = new TimeOnly(8, 0).AddMinutes(45 * i + (i >= 4 ? 20 : 0)); // 20-minute break after the fourth period
            foreach (var section in sections.Where(x => x.CourseId == subjectCourses[i].CourseId && x.ScheduleDays == ScheduleDays.None))
            {
                section.AssignInstructor(i % 2 == 0 ? teacher.Id : vicePrincipal.Id);
                section.UpdateSchedule(class7A.RoomNumber, DaysForPeriods(subjectCourses[i].PeriodsPerWeek), start, start.AddMinutes(40), class7A.Capacity);
            }
        }
        await _context.SaveChangesAsync(ct);

        // Two Grade 7 pupils: Hana (in 7A, with her father as guardian) and Abel (not yet placed, to try placement with).
        var pupilUser = await GetOrCreateUserAsync($"hana.tesfaye@{K12DemoDomain}", "Pupil@1234!", "Hana", "Tesfaye", "+251-911-000201",
            roles[UserRoleType.Student].Id, ct);
        var guardianUser = await GetOrCreateUserAsync($"tesfaye.alemu@{K12DemoDomain}", "Guardian@1234!", "Tesfaye", "Alemu", "+251-911-000202",
            roles[UserRoleType.Guardian].Id, ct);
        // Phase E: the guardian can also sign in with his phone number; pupils can sign in with their student ID.
        if (guardianUser.Username == null)
        {
            guardianUser.SetUsername("+251911000202");
            await _context.SaveChangesAsync(ct);
        }
        var secondPupilUser = await GetOrCreateUserAsync($"abel.kebede@{K12DemoDomain}", "Pupil@1234!", "Abel", "Kebede", "+251-911-000203",
            roles[UserRoleType.Student].Id, ct);

        var pupil = await _context.Students.FirstOrDefaultAsync(s => s.UserId == pupilUser.Id, ct);
        if (pupil == null)
        {
            pupil = new Student(pupilUser.Id, "STU-2026-0701", grade7.Id, new DateOnly(2020, 9, 14), currentSemesterId: first.Id);
            _context.Students.Add(pupil);
            _context.FinancialAccounts.Add(new FinancialAccount(pupil.Id, "ACC-STU-2026-0701"));
            _context.GuardianLinks.Add(new GuardianLink(guardianUser.Id, pupil.Id, "Father", registrar.Id));
            await _context.SaveChangesAsync(ct);
        }
        if (!await _context.Students.AnyAsync(s => s.UserId == secondPupilUser.Id, ct))
        {
            var abel = new Student(secondPupilUser.Id, "STU-2026-0702", grade7.Id, new DateOnly(2021, 9, 13), currentSemesterId: first.Id);
            _context.Students.Add(abel);
            _context.FinancialAccounts.Add(new FinancialAccount(abel.Id, "ACC-STU-2026-0702"));
            await _context.SaveChangesAsync(ct);
        }

        if (!await _context.ClassGroupMembers.AnyAsync(m => m.StudentId == pupil.Id && m.AcademicCalendarYearId == year.Id && m.LeftOn == null, ct))
        {
            _context.ClassGroupMembers.Add(new ClassGroupMember(class7A, pupil.Id, year.StartDate));
            await _context.SaveChangesAsync(ct);
        }
        await ClassRules.EnrolAsync(_context, pupil.Id, sections, ct);
        await _context.SaveChangesAsync(ct);
        foreach (var section in sections) await GradePosting.EnsureRecordsAsync(_context, section.Id, ct); // phase-A demo enrolments had none

        _logger.LogInformation("K-12 demo school seeded.");
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($@"
========================================================================================
           K-12 DEMO SCHOOL (Institution:Mode = K12) - DEVELOPMENT CREDENTIALS
========================================================================================
Shown as          | Name            | Email                        | Password
------------------|-----------------|------------------------------|-----------------
Principal         | Dawit Haile     | dawit.haile@{K12DemoDomain}      | Principal@1234!
Vice principal    | Selam Getachew  | selam.getachew@{K12DemoDomain}   | Vice@1234!
Teacher (7A home) | Meron Bekele    | meron.bekele@{K12DemoDomain}     | Teacher@1234!
Registrar         | Yared Mekonnen  | yared.mekonnen@{K12DemoDomain}   | Registrar@1234!
Cashier           | Lidya Assefa    | lidya.assefa@{K12DemoDomain}     | Cashier@1234!
Finance           | Samuel Girma    | samuel.girma@{K12DemoDomain}     | Finance@1234!
Pupil (Grade 7 A) | Hana Tesfaye    | STU-2026-0701 or the email below | Pupil@1234!
                  |                 | hana.tesfaye@{K12DemoDomain}     |
Pupil (no class)  | Abel Kebede     | abel.kebede@{K12DemoDomain}      | Pupil@1234!
Guardian          | Tesfaye Alemu   | 0911 000 202 or the email below  | Guardian@1234!
                  |                 | tesfaye.alemu@{K12DemoDomain}    |
========================================================================================");
        Console.ResetColor();
    }

    private async Task<Semester> GetOrCreateSchoolSemesterAsync(Guid yearId, string name, SemesterTerm term, DateOnly start, DateOnly end, bool isCurrent, CancellationToken ct)
    {
        var semester = await _context.Semesters.FirstOrDefaultAsync(s => s.AcademicCalendarYearId == yearId && s.Name == name, ct);
        if (semester != null) return semester;

        // Schools do not self-register; the registration and add/drop dates are set to the semester start and unused.
        var startUtc = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        semester = new Semester(yearId, name, term, start, end,
            registrationStartDateUtc: startUtc.AddDays(-14),
            registrationEndDateUtc: startUtc,
            addDropDeadlineUtc: startUtc,
            gradeSubmissionDeadlineUtc: end.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(14),
            isCurrent: isCurrent);
        _context.Semesters.Add(semester);
        await _context.SaveChangesAsync(ct);
        return semester;
    }

    private static ScheduleDays DaysForPeriods(int periodsPerWeek) => periodsPerWeek switch
    {
        >= 5 => ScheduleDays.Monday | ScheduleDays.Tuesday | ScheduleDays.Wednesday | ScheduleDays.Thursday | ScheduleDays.Friday,
        4 => ScheduleDays.Monday | ScheduleDays.Tuesday | ScheduleDays.Wednesday | ScheduleDays.Thursday,
        3 => ScheduleDays.Monday | ScheduleDays.Wednesday | ScheduleDays.Friday,
        2 => ScheduleDays.Tuesday | ScheduleDays.Thursday,
        _ => ScheduleDays.Friday
    };
}
