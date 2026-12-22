using SMS.Domain.Entities.Coursework;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using Microsoft.Extensions.Options;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Infrastructure.Persistence;

public partial class DatabaseSeeder
{
    private readonly SMSDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly InstitutionOptions _institution;
    private readonly IInstitutionSettingsProvider _settingsProvider;

    public DatabaseSeeder(
        SMSDbContext context,
        IPasswordHasher _hasher,
        ILogger<DatabaseSeeder> logger,
        IOptions<InstitutionOptions> institution,
        IInstitutionSettingsProvider settingsProvider)
    {
        _context = context;
        _passwordHasher = _hasher;
        _logger = logger;
        _institution = institution.Value;
        _settingsProvider = settingsProvider;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Beginning database seeding process...");

        // Apply pending EF Core migrations (never EnsureCreated: it bypasses migration history)
        await _context.Database.MigrateAsync(cancellationToken);

        // 1. Roles
        await SeedRolesAsync(cancellationToken);

        // 1b. School type (Institution:Mode), fixed on first start. A K-12 install gets a demo school instead of a university.
        var settings = await InstitutionSettingsInitializer.EnsureAsync(_context, _institution, cancellationToken);
        _settingsProvider.Invalidate();
        if (settings.Mode == InstitutionMode.K12)
        {
            await SeedK12DemoAsync(cancellationToken);
            return;
        }

        // 2. Department & Program
        var (department, program) = await SeedAcademicStructuresAsync(cancellationToken);

        // 3. Courses & Prerequisites
        var (cs101, cs201, cs301, cs350) = await SeedCoursesAsync(department.Id, cancellationToken);

        // 4. Academic Calendar & Active Semester
        var (calendarYear, fallSemester) = await SeedCalendarAsync(cancellationToken);

        // 5. Staff & Faculty Users
        var users = await SeedUsersAsync(cancellationToken);

        // 6. Update Department Leadership
        department.AssignLeadership(users.Dean.Id, users.Chair.Id);
        await _context.SaveChangesAsync(cancellationToken);

        // 7. Faculty Profiles
        await SeedFacultyProfilesAsync(department.Id, users, cancellationToken);

        // 8. Course Sections
        await SeedSectionsAsync(fallSemester.Id, cs301.Id, cs350.Id, users.Teacher.Id, users.Chair.Id, cancellationToken);

        // 9. Fee Structure
        var feeStructure = await SeedFeeStructureAsync(program.Id, calendarYear.Id, cancellationToken);

        // 10. Student Profile & Financial Account
        await SeedStudentDataAsync(users.Student.Id, program.Id, fallSemester.Id, cancellationToken);

        // 11. Academic history, so the demo student meets prerequisites and has real grades behind the GPA
        await SeedAcademicHistoryAsync(users.Student.Id, users.Teacher.Id, cs101, cs201, cs301, fallSemester, cancellationToken);

        _logger.LogInformation("Database seeding completed successfully.");

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(@"
========================================================================================
           UNIVERSITY MANAGEMENT SYSTEM (SMS/LMS) - 2026 TEST CREDENTIALS
========================================================================================
Role               | Name                | Email                            | Password
-------------------|---------------------|----------------------------------|--------------
1. Student         | Alex Rivera         | alex.rivera@university.edu       | Student@1234!
2. Teacher/Faculty | Dr. Alan Turing     | alan.turing@university.edu       | Faculty@1234!
3. Registrar       | Dr. Elizabeth Vance | elizabeth.vance@university.edu   | Registrar@1234!
4. Secretary       | Clara Oswald        | clara.oswald@university.edu      | Secretary@1234!
5. Cashier         | Sarah Jenkins       | sarah.jenkins@university.edu     | Cashier@1234!
6. Finance Manager | Robert Fischer      | robert.fischer@university.edu    | Finance@1234!
7. Department Head | Prof. Linus Torvalds| linus.torvalds@university.edu    | Chair@1234!
8. Dean / VP       | Margaret Hamilton   | margaret.hamilton@university.edu | Dean@1234!
========================================================================================");
        Console.ResetColor();
    }

    private async Task SeedRolesAsync(CancellationToken ct)
    {
        var existingRoles = await _context.Roles.ToDictionaryAsync(r => r.RoleType, ct);

        foreach (UserRoleType roleType in Enum.GetValues<UserRoleType>())
        {
            if (!existingRoles.ContainsKey(roleType))
            {
                var role = new Role(roleType, $"{roleType} system role with standard permissions.");
                _context.Roles.Add(role);
            }
        }

        await _context.SaveChangesAsync(ct);
    }

    private async Task<(Department Department, Program Program)> SeedAcademicStructuresAsync(CancellationToken ct)
    {
        var department = await _context.Departments
            .FirstOrDefaultAsync(d => d.Code == "CSE", ct);

        if (department == null)
        {
            department = new Department("CSE", "Computer Science & Engineering");
            _context.Departments.Add(department);
            await _context.SaveChangesAsync(ct);
        }

        var program = await _context.Programs
            .FirstOrDefaultAsync(p => p.Code == "BSCS", ct);

        if (program == null)
        {
            program = new Program(
                department.Id,
                "BSCS",
                "B.S. in Computer Science",
                DegreeType.Bachelor,
                totalCreditsRequired: 120,
                minimumGraduationGpa: 2.00m);
            _context.Programs.Add(program);
            await _context.SaveChangesAsync(ct);
        }

        return (department, program);
    }

    private async Task<(Course CS101, Course CS201, Course CS301, Course CS350)> SeedCoursesAsync(Guid departmentId, CancellationToken ct)
    {
        var courses = await _context.Courses.ToDictionaryAsync(c => c.Code, ct);

        if (!courses.TryGetValue("CS101", out var cs101))
        {
            cs101 = new Course(departmentId, "CS101", "Introduction to Computer Science & Programming", "Foundations of computation, algorithms, and Python programming.", 3, 3, 2, hasLabFee: true);
            _context.Courses.Add(cs101);
        }

        if (!courses.TryGetValue("CS201", out var cs201))
        {
            cs201 = new Course(departmentId, "CS201", "Data Structures & Algorithms", "Abstract data types, complexity analysis, trees, graphs, and dynamic programming.", 4, 3, 2, hasLabFee: true);
            _context.Courses.Add(cs201);
        }

        if (!courses.TryGetValue("CS301", out var cs301))
        {
            cs301 = new Course(departmentId, "CS301", "Database Management Systems", "Relational algebra, SQL, indexing, transaction management, and ACID properties.", 3, 3, 1, hasLabFee: true);
            _context.Courses.Add(cs301);
        }

        if (!courses.TryGetValue("CS350", out var cs350))
        {
            cs350 = new Course(departmentId, "CS350", "Operating Systems & Distributed Architecture", "Processes, threads, synchronization, memory management, and virtualization.", 4, 3, 2, hasLabFee: true);
            _context.Courses.Add(cs350);
        }

        await _context.SaveChangesAsync(ct);

        // Prerequisites
        var existingPrereqs = await _context.CoursePrerequisites.ToListAsync(ct);

        if (!existingPrereqs.Any(p => p.CourseId == cs201.Id && p.PrerequisiteCourseId == cs101.Id))
        {
            _context.CoursePrerequisites.Add(new CoursePrerequisite(cs201.Id, cs101.Id, "C", PrerequisiteType.HardPrerequisite));
        }

        if (!existingPrereqs.Any(p => p.CourseId == cs301.Id && p.PrerequisiteCourseId == cs201.Id))
        {
            _context.CoursePrerequisites.Add(new CoursePrerequisite(cs301.Id, cs201.Id, "C", PrerequisiteType.HardPrerequisite));
        }

        if (!existingPrereqs.Any(p => p.CourseId == cs350.Id && p.PrerequisiteCourseId == cs201.Id))
        {
            _context.CoursePrerequisites.Add(new CoursePrerequisite(cs350.Id, cs201.Id, "C", PrerequisiteType.HardPrerequisite));
        }

        await _context.SaveChangesAsync(ct);

        return (cs101, cs201, cs301, cs350);
    }

    private async Task<(AcademicCalendarYear Year, Semester FallSemester)> SeedCalendarAsync(CancellationToken ct)
    {
        var year = await _context.AcademicCalendarYears
            .FirstOrDefaultAsync(y => y.Name == "2026-2027", ct);

        if (year == null)
        {
            year = new AcademicCalendarYear(
                "2026-2027",
                new DateOnly(2026, 8, 15),
                new DateOnly(2027, 6, 15),
                isActive: true);
            _context.AcademicCalendarYears.Add(year);
            await _context.SaveChangesAsync(ct);
        }

        var fallSemester = await _context.Semesters
            .FirstOrDefaultAsync(s => s.AcademicCalendarYearId == year.Id && s.Name == "Fall 2026", ct);

        if (fallSemester == null)
        {
            fallSemester = new Semester(
                year.Id,
                "Fall 2026",
                SemesterTerm.Fall,
                new DateOnly(2026, 9, 1),
                new DateOnly(2026, 12, 20),
                registrationStartDateUtc: DateTime.UtcNow.AddMonths(-1),
                registrationEndDateUtc: DateTime.UtcNow.AddMonths(1),
                addDropDeadlineUtc: DateTime.UtcNow.AddMonths(1).AddDays(5),
                gradeSubmissionDeadlineUtc: DateTime.UtcNow.AddMonths(2),
                isCurrent: true);
            _context.Semesters.Add(fallSemester);
            await _context.SaveChangesAsync(ct);
        }

        return (year, fallSemester);
    }

    private record SeedUserSet(
        User Student,
        User Teacher,
        User Registrar,
        User Secretary,
        User Cashier,
        User Finance,
        User Chair,
        User Dean);

    private async Task<SeedUserSet> SeedUsersAsync(CancellationToken ct)
    {
        var roles = await _context.Roles.ToDictionaryAsync(r => r.RoleType, ct);

        var student = await GetOrCreateUserAsync(
            "alex.rivera@university.edu",
            "Student@1234!",
            "Alex",
            "Rivera",
            "+1-555-0100",
            roles[UserRoleType.Student].Id,
            ct);

        var teacher = await GetOrCreateUserAsync(
            "alan.turing@university.edu",
            "Faculty@1234!",
            "Alan",
            "Turing",
            "+1-555-0200",
            roles[UserRoleType.Teacher].Id,
            ct);

        var registrar = await GetOrCreateUserAsync(
            "elizabeth.vance@university.edu",
            "Registrar@1234!",
            "Elizabeth",
            "Vance",
            "+1-555-0300",
            roles[UserRoleType.Registrar].Id,
            ct);

        var secretary = await GetOrCreateUserAsync(
            "clara.oswald@university.edu",
            "Secretary@1234!",
            "Clara",
            "Oswald",
            "+1-555-0400",
            roles[UserRoleType.Secretary].Id,
            ct);

        var cashier = await GetOrCreateUserAsync(
            "sarah.jenkins@university.edu",
            "Cashier@1234!",
            "Sarah",
            "Jenkins",
            "+1-555-0500",
            roles[UserRoleType.Cashier].Id,
            ct);

        var finance = await GetOrCreateUserAsync(
            "robert.fischer@university.edu",
            "Finance@1234!",
            "Robert",
            "Fischer",
            "+1-555-0600",
            roles[UserRoleType.FinanceOfficer].Id,
            ct,
            roles[UserRoleType.FinanceDirector].Id);

        var chair = await GetOrCreateUserAsync(
            "linus.torvalds@university.edu",
            "Chair@1234!",
            "Linus",
            "Torvalds",
            "+1-555-0700",
            roles[UserRoleType.DepartmentHead].Id,
            ct,
            roles[UserRoleType.Teacher].Id);

        var dean = await GetOrCreateUserAsync(
            "margaret.hamilton@university.edu",
            "Dean@1234!",
            "Margaret",
            "Hamilton",
            "+1-555-0800",
            roles[UserRoleType.Dean].Id,
            ct,
            roles[UserRoleType.AcademicVP].Id);

        return new SeedUserSet(student, teacher, registrar, secretary, cashier, finance, chair, dean);
    }

    private async Task<User> GetOrCreateUserAsync(
        string email,
        string password,
        string firstName,
        string lastName,
        string phoneNumber,
        Guid primaryRoleId,
        CancellationToken ct,
        Guid? secondaryRoleId = null)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        if (user == null)
        {
            var hash = _passwordHasher.HashPassword(password);
            user = new User(normalizedEmail, hash, firstName, lastName, phoneNumber);
            _context.Users.Add(user);
            await _context.SaveChangesAsync(ct);

            _context.UserRoles.Add(new UserRole(user.Id, primaryRoleId));
            if (secondaryRoleId.HasValue && secondaryRoleId.Value != primaryRoleId)
            {
                _context.UserRoles.Add(new UserRole(user.Id, secondaryRoleId.Value));
            }
            await _context.SaveChangesAsync(ct);
        }

        return user;
    }

    private async Task SeedFacultyProfilesAsync(Guid departmentId, SeedUserSet users, CancellationToken ct)
    {
        if (!await _context.FacultyProfiles.AnyAsync(f => f.UserId == users.Teacher.Id, ct))
        {
            _context.FacultyProfiles.Add(new FacultyProfile(
                users.Teacher.Id,
                departmentId,
                "Associate Professor of Computing",
                "TECH-401",
                maxTeachingLoadCredits: 12));
        }

        if (!await _context.FacultyProfiles.AnyAsync(f => f.UserId == users.Chair.Id, ct))
        {
            _context.FacultyProfiles.Add(new FacultyProfile(
                users.Chair.Id,
                departmentId,
                "Professor & Chair of Computer Science",
                "TECH-101",
                maxTeachingLoadCredits: 9));
        }

        await _context.SaveChangesAsync(ct);
    }

    private async Task SeedSectionsAsync(Guid semesterId, Guid cs301Id, Guid cs350Id, Guid teacherId, Guid chairId, CancellationToken ct)
    {
        var existingSections = await _context.CourseSections.ToListAsync(ct);

        if (!existingSections.Any(s => s.SemesterId == semesterId && s.CourseId == cs301Id && s.SectionNumber == "01"))
        {
            _context.CourseSections.Add(new CourseSection(
                cs301Id,
                semesterId,
                "01",
                "TECH-204",
                ScheduleDays.Monday | ScheduleDays.Wednesday,
                new TimeOnly(9, 0),
                new TimeOnly(10, 30),
                maxCapacity: 35,
                instructorId: teacherId));
        }

        if (!existingSections.Any(s => s.SemesterId == semesterId && s.CourseId == cs350Id && s.SectionNumber == "01"))
        {
            _context.CourseSections.Add(new CourseSection(
                cs350Id,
                semesterId,
                "01",
                "TECH-310",
                ScheduleDays.Tuesday | ScheduleDays.Thursday,
                new TimeOnly(11, 0),
                new TimeOnly(12, 30),
                maxCapacity: 30,
                instructorId: chairId));
        }

        await _context.SaveChangesAsync(ct);
    }

    private async Task<FeeStructure> SeedFeeStructureAsync(Guid programId, Guid calendarYearId, CancellationToken ct)
    {
        var feeStructure = await _context.FeeStructures
            .FirstOrDefaultAsync(f => f.ProgramId == programId && f.AcademicCalendarYearId == calendarYearId, ct);

        if (feeStructure == null)
        {
            feeStructure = new FeeStructure(
                programId,
                calendarYearId,
                perCreditRate: Money.From(350.00m),
                registrationFee: Money.From(50.00m),
                labFeeRate: Money.From(150.00m),
                latePenaltyPercentage: 5.0m);

            _context.FeeStructures.Add(feeStructure);
            await _context.SaveChangesAsync(ct);
        }

        return feeStructure;
    }

    private async Task SeedStudentDataAsync(Guid userId, Guid programId, Guid semesterId, CancellationToken ct)
    {
        var student = await _context.Students
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        if (student == null)
        {
            student = new Student(
                userId,
                "STU-2026-0042",
                programId,
                new DateOnly(2024, 9, 1),
                currentSemesterId: semesterId);

            student.UpdateGpa(currentGpa: 3.78m, cumulativeGpa: 3.78m, creditsEarned: 64);
            _context.Students.Add(student);
            await _context.SaveChangesAsync(ct);
        }

        var account = await _context.FinancialAccounts
            .FirstOrDefaultAsync(a => a.StudentId == student.Id, ct);

        if (account == null)
        {
            account = new FinancialAccount(student.Id, "ACC-STU-2026-0042");
            _context.FinancialAccounts.Add(account);
            await _context.SaveChangesAsync(ct);

            // Generate realistic active semester invoice for $1,250 with a $150 deposit paid, leaving balance of $1,100
            var invoice = new StudentInvoice(
                account.Id,
                student.Id,
                semesterId,
                "INV-2026-0042",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)));

            invoice.AddLineItem("CS301 Database Systems Tuition (3 Credits)", 3, Money.From(350.00m), InvoiceItemType.TuitionCredit);
            invoice.AddLineItem("CS301 Database Systems Laboratory Usage Fee", 1, Money.From(150.00m), InvoiceItemType.LabFee);
            invoice.AddLineItem("Fall 2026 Student Registration & Technology Fee", 1, Money.From(50.00m), InvoiceItemType.RegistrationFee);

            invoice.Issue();
            invoice.RecordPayment(Money.From(150.00m));

            account.ApplyDebit(Money.From(1250.00m));
            account.ApplyCredit(Money.From(150.00m));

            _context.StudentInvoices.Add(invoice);
            await _context.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Alex passed CS101 and CS201 last term (so CS301 and CS350 are open to them) and is enrolled in CS301 now, matching the
    /// seeded Fall invoice. Grades are posted like real ones: approved, enrollments completed, GPA recomputed from them.
    /// </summary>
    private async Task SeedAcademicHistoryAsync(Guid studentUserId, Guid teacherId, Course cs101, Course cs201, Course cs301, Semester fall, CancellationToken ct)
    {
        var student = await _context.Students.FirstAsync(s => s.UserId == studentUserId, ct);
        if (await _context.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.CourseSection.CourseId == cs101.Id, ct)) return;

        var pastYear = await _context.AcademicCalendarYears.FirstOrDefaultAsync(y => y.Name == "2025-2026", ct);
        if (pastYear == null)
        {
            pastYear = new AcademicCalendarYear("2025-2026", new DateOnly(2025, 8, 15), new DateOnly(2026, 6, 15), isActive: false);
            _context.AcademicCalendarYears.Add(pastYear);
            await _context.SaveChangesAsync(ct);
        }
        var spring = await _context.Semesters.FirstOrDefaultAsync(s => s.AcademicCalendarYearId == pastYear.Id && s.Name == "Spring 2026", ct);
        if (spring == null)
        {
            spring = new Semester(pastYear.Id, "Spring 2026", SemesterTerm.Spring, new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 10),
                DateTime.UtcNow.AddMonths(-11), DateTime.UtcNow.AddMonths(-10), DateTime.UtcNow.AddMonths(-10).AddDays(10), DateTime.UtcNow.AddMonths(-6), isCurrent: false);
            _context.Semesters.Add(spring);
            await _context.SaveChangesAsync(ct);
        }

        async Task Pass(Course course, string room, ScheduleDays days, decimal continuous, decimal exam)
        {
            var section = new CourseSection(course.Id, spring.Id, "01", room, days, new TimeOnly(9, 0), new TimeOnly(10, 30), maxCapacity: 40, instructorId: teacherId);
            _context.CourseSections.Add(section);
            var enrollment = new Enrollment(student.Id, section.Id, spring.Id);
            _context.Enrollments.Add(enrollment);
            var grade = new GradeRecord(enrollment.Id, student.Id, section.Id);
            grade.UpdateScores(continuous, exam);
            grade.SubmitToRegistrar();
            grade.ApproveByRegistrar();
            enrollment.Complete(grade.GradePoints > 0m);
            _context.GradeRecords.Add(grade);
            await _context.SaveChangesAsync(ct);
        }
        await Pass(cs101, "TECH-101", ScheduleDays.Monday | ScheduleDays.Wednesday, 36m, 52m);
        await Pass(cs201, "TECH-102", ScheduleDays.Tuesday | ScheduleDays.Thursday, 34m, 48m);

        var cs301Section = await _context.CourseSections.FirstOrDefaultAsync(s => s.SemesterId == fall.Id && s.CourseId == cs301.Id && s.SectionNumber == "01", ct);
        if (cs301Section != null && !await _context.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.CourseSectionId == cs301Section.Id, ct))
        {
            var enrollment = new Enrollment(student.Id, cs301Section.Id, fall.Id);
            cs301Section.IncrementEnrollment();
            _context.Enrollments.Add(enrollment);
            _context.GradeRecords.Add(new GradeRecord(enrollment.Id, student.Id, cs301Section.Id));
            await _context.SaveChangesAsync(ct);
        }

        await SMS.Application.Features.Grades.GradePosting.RecalculateStudentAsync(_context, student.Id, spring.Id, ct);
        await _context.SaveChangesAsync(ct);
    }
}
