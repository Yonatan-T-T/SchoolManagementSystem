using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Classes;
using SMS.Application.Features.FinancePortal.Commands;
using SMS.Application.Features.FinancePortal.Queries;
using SMS.Application.Features.SchoolFees;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.StudentPortal.Queries;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

/// <summary>K-12 phase D: monthly fees per grade, the yearly registration fee, late fees, holds on overdue fees, and waivers.</summary>
public class SchoolFeesTests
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

    /// <summary>A school with Grades 7 and 8, a year that started 70 days ago, class 7A with three pupils and a guardian for the first.</summary>
    private sealed record School(
        TestHarness H, SwitchableUser User, Guid Fin, Guid YearId, Guid Grade7Id, Guid Grade8Id, Guid ClassId, Guid MathCourseId,
        List<Guid> Pupils, List<Guid> PupilUsers, Guid GuardianUserId) : IDisposable
    {
        public void Dispose() => H.Dispose();

        public async Task<T> Send<T>(IRequest<T> request)
        {
            using var scope = H.NewScope();
            return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
        }

        public async Task<T> Db<T>(Func<SMSDbContext, Task<T>> f)
        {
            using var scope = H.NewScope();
            return await f(scope.ServiceProvider.GetRequiredService<SMSDbContext>());
        }
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private static DateOnly ThisMonth => new(Today.Year, Today.Month, 1);
    private static DateOnly LastMonth => ThisMonth.AddMonths(-1);

    private static async Task<User> AddUserAsync(SMSDbContext db, string email, string first, Role role)
    {
        var user = new User(email, "not-a-real-hash", first, "Test");
        db.Users.Add(user);
        db.UserRoles.Add(new UserRole(user.Id, role.Id));
        await db.SaveChangesAsync();
        return user;
    }

    private static async Task<School> SchoolAsync(InstitutionMode mode = InstitutionMode.K12)
    {
        var user = new SwitchableUser();
        var h = new TestHarness(services =>
        {
            services.Configure<InstitutionOptions>(o => o.Mode = mode);
            services.AddSingleton<ICurrentUserService>(user);
        });
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();
        var financeRole = new Role(UserRoleType.FinanceDirector, "Finance");
        db.Roles.Add(financeRole);
        await db.SaveChangesAsync();
        var finance = await AddUserAsync(db, "samuel@school.test", "Samuel", financeRole);
        if (mode != InstitutionMode.K12)
            return new School(h, user, finance.Id, default, default, default, default, default, new(), new(), default);

        user.SignInAs(finance.Id, "Registrar");

        await m.Send(new SetUpGradesCommand(7, 8));
        var yearId = await m.Send(new SetUpSchoolYearCommand("2026/27", Today.AddDays(-70), Today.AddDays(40), Today.AddDays(50), Today.AddDays(200), MakeCurrent: true));
        var grade7 = await db.Programs.FirstAsync(p => p.GradeOrder == 7);
        var grade8 = await db.Programs.FirstAsync(p => p.GradeOrder == 8);
        var math = await m.Send(new AddGradeSubjectCommand(grade7.Id, "MATH", "Mathematics", 5));

        var studentRole = new Role(UserRoleType.Student, "Student");
        var guardianRole = new Role(UserRoleType.Guardian, "Guardian");
        db.Roles.AddRange(studentRole, guardianRole);
        await db.SaveChangesAsync();

        var ids = new List<Guid>();
        var userIds = new List<Guid>();
        foreach (var (first, n) in new[] { ("Hana", 1), ("Abel", 2), ("Liya", 3) })
        {
            var u = await AddUserAsync(db, $"{first.ToLowerInvariant()}@school.test", first, studentRole);
            var s = new Student(u.Id, $"STU-{n}", grade7.Id, Today.AddYears(-1));
            db.Students.Add(s);
            ids.Add(s.Id);
            userIds.Add(u.Id);
        }
        var guardian = await AddUserAsync(db, "tesfaye@school.test", "Tesfaye", guardianRole);
        db.GuardianLinks.Add(new GuardianLink(guardian.Id, ids[0], "Father", guardian.Id));
        await db.SaveChangesAsync();

        var classId = await m.Send(new CreateClassGroupCommand(yearId, grade7.Id, "A", "Room 1", 40, null));
        await m.Send(new PlacePupilsCommand(classId, ids.ToList()));
        // Placing pupils dates the place today; date it from the start of the year so every month of the year is billed.
        foreach (var member in await db.ClassGroupMembers.Where(x => x.ClassGroupId == classId).ToListAsync())
            db.Entry(member).Property(nameof(ClassGroupMember.JoinedOn)).CurrentValue = Today.AddDays(-70);
        await db.SaveChangesAsync();

        return new School(h, user, finance.Id, yearId, grade7.Id, grade8.Id, classId, math.CourseId, ids, userIds, guardian.Id);
    }

    private static Task<Guid> SetGrade7FeeAsync(School s, decimal monthly = 1500m, decimal registration = 2000m, decimal late = 5m) =>
        s.Send(new SetMonthlyFeeCommand(s.Grade7Id, s.YearId, monthly, registration, late));

    private static Task<List<StudentInvoice>> BillsAsync(School s, Guid pupil) =>
        s.Db(db => db.StudentInvoices.Include(i => i.LineItems).Where(i => i.StudentId == pupil).OrderBy(i => i.BillingMonth).ToListAsync());

    // ---------- Gates ----------

    [Fact]
    public async Task AUniversity_RefusesMonthlyFeeRequests()
    {
        using var s = await SchoolAsync(InstitutionMode.University);
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new GetMonthlyFeesQuery(id)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new SetMonthlyFeeCommand(id, id, 1, 1, 5)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new GenerateMonthlyBillsCommand(id, ThisMonth, null, id)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new GetMonthBillsQuery(id, ThisMonth)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new ApplyLateFeesCommand(id)));
    }

    [Fact]
    public async Task ASchool_RefusesPerCreditFeesAndSemesterInvoices()
    {
        using var s = await SchoolAsync();
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new ConfigureFeeStructureCommand(s.Grade7Id, s.YearId, 100, 100, 0, 5)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new GenerateSemesterInvoicesCommand(Guid.NewGuid(), s.Fin)));
    }

    // ---------- Billing ----------

    [Fact]
    public async Task AMonthsBills_ChargeTheClassGradesFee_AddTheRegistrationFeeOnce_AndNeverTwice()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s);

        var first = await s.Send(new GenerateMonthlyBillsCommand(s.YearId, LastMonth, null, s.Fin));
        Assert.Equal(3, first.Created);
        Assert.Equal(0, first.AlreadyBilled);
        Assert.Empty(first.GradesWithoutFee);
        Assert.Equal(3 * 3500m, first.TotalBilled);

        var again = await s.Send(new GenerateMonthlyBillsCommand(s.YearId, LastMonth.AddDays(14), null, s.Fin));
        Assert.Equal(0, again.Created);
        Assert.Equal(3, again.AlreadyBilled);

        var next = await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, null, s.Fin));
        Assert.Equal(3, next.Created);
        Assert.Equal(3 * 1500m, next.TotalBilled);

        var bills = await BillsAsync(s, s.Pupils[0]);
        Assert.Equal(2, bills.Count);
        Assert.Equal(LastMonth, bills[0].BillingMonth);
        Assert.Equal(LastMonth.AddDays(SchoolFeeRules.DefaultDueDay - 1), bills[0].DueDate);
        Assert.Equal(3500m, bills[0].NetAmountDue.Amount);
        Assert.Single(bills[0].LineItems, li => li.ItemType == InvoiceItemType.RegistrationFee);
        Assert.Equal(1500m, bills[1].NetAmountDue.Amount);
        Assert.DoesNotContain(bills[1].LineItems, li => li.ItemType == InvoiceItemType.RegistrationFee);
        Assert.All(bills, b => Assert.Equal(InvoiceStatus.Issued, b.Status));

        var account = await s.Db(db => db.FinancialAccounts.FirstAsync(a => a.StudentId == s.Pupils[0]));
        Assert.Equal(5000m, account.CurrentBalance.Amount);
        Assert.Equal(2, await s.Db(db => db.FinancialLedgerEntries.CountAsync(e => e.FinancialAccountId == account.Id && e.TransactionType == FinancialLedgerEntryType.InvoiceDebit)));

        // The guardian is told about each bill.
        Assert.Equal(2, await s.Db(db => db.Notifications.CountAsync(n => n.UserId == s.GuardianUserId && n.Title.StartsWith("School fees"))));

        var summary = await s.Send(new GetMonthlyFeesQuery(s.YearId));
        Assert.Equal(s.YearId, (await s.Send(new GetMonthlyFeesQuery())).YearId); // the current year when none is chosen
        Assert.Single(summary.Years);
        var grade7 = summary.Grades.Single(g => g.ProgramId == s.Grade7Id);
        Assert.True(grade7.IsSet);
        Assert.Equal(3, grade7.Pupils);
        Assert.False(summary.Grades.Single(g => g.ProgramId == s.Grade8Id).IsSet);
        Assert.Equal(3 * 3500m, summary.Months.Single(mo => mo.Month == LastMonth).Billed);
    }

    [Fact]
    public async Task APromotedPupil_IsStillBilledTheGradeOfTheirClass()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s, monthly: 1500m, registration: 0m);
        await s.Send(new SetMonthlyFeeCommand(s.Grade8Id, s.YearId, 9999m, 0m, 5m));

        // Promotion approved early moves the pupil's grade to Grade 8 before the year ends; they are still in 7A.
        await s.Db(async db =>
        {
            var pupil = await db.Students.FirstAsync(x => x.Id == s.Pupils[0]);
            pupil.MoveToGrade(s.Grade8Id);
            return await db.SaveChangesAsync();
        });

        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, null, s.Fin));
        var bill = Assert.Single(await BillsAsync(s, s.Pupils[0]));
        Assert.Equal(1500m, bill.NetAmountDue.Amount);
        Assert.Equal(s.Grade7Id, bill.BillingProgramId);
    }

    [Fact]
    public async Task GradesWithoutAFee_AreReported_AndPupilsOutsideAClass_AreCounted()
    {
        using var s = await SchoolAsync();
        await s.Db(async db =>
        {
            var u = new User("kidus@school.test", "x", "Kidus", "Test");
            db.Users.Add(u);
            db.Students.Add(new Student(u.Id, "STU-9", s.Grade8Id, Today));
            return await db.SaveChangesAsync();
        });

        var result = await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, null, s.Fin));
        Assert.Equal(0, result.Created);
        Assert.Equal(new[] { "Grade 7" }, result.GradesWithoutFee);
        Assert.Equal(1, result.NotInAClass);
    }

    [Fact]
    public async Task APupilAdmittedDuringTheYear_IsBilledFromTheMonthOfAdmission()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s, monthly: 1000m, registration: 500m);
        // Kidus is admitted today and placed in 7A; his place counts from the start of the year, like every first placement.
        var kidus = await s.Db(async db =>
        {
            var u = new User("kidus@school.test", "x", "Kidus", "Test");
            db.Users.Add(u);
            var pupil = new Student(u.Id, "STU-4", s.Grade7Id, Today);
            db.Students.Add(pupil);
            await db.SaveChangesAsync();
            return pupil.Id;
        });
        await s.Send(new PlacePupilsCommand(s.ClassId, new List<Guid> { kidus }));

        var last = await s.Send(new GenerateMonthlyBillsCommand(s.YearId, LastMonth, null, s.Fin));
        Assert.Equal(3, last.Created);
        Assert.Equal(1, last.NotInAClass);
        Assert.Empty(await BillsAsync(s, kidus));

        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, null, s.Fin));
        var bill = Assert.Single(await BillsAsync(s, kidus));
        Assert.Equal(1500m, bill.NetAmountDue.Amount); // his first bill carries the registration fee
    }

    [Fact]
    public void AMonthIsBilled_WhenAtLeastHalfOfItIsInTheSchoolYear()
    {
        var year = new AcademicCalendarYear("2026/27", new DateOnly(2026, 9, 14), new DateOnly(2027, 7, 2));
        var months = SchoolFeeRules.MonthsOf(year);
        Assert.Equal(10, months.Count);
        Assert.Equal(new DateOnly(2026, 9, 1), months[0]);   // 17 of 30 days
        Assert.Equal(new DateOnly(2027, 6, 1), months[^1]);  // July has 2 days: not billed
        Assert.False(SchoolFeeRules.IsBilledMonth(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 17), new DateOnly(2027, 6, 30))); // 14 of 30
    }

    [Fact]
    public async Task AMonthOutsideTheSchoolYear_IsRefused()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth.AddMonths(-6), null, s.Fin)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth.AddMonths(12), null, s.Fin)));
    }

    // ---------- Late fees, holds, payments, waivers ----------

    [Fact]
    public async Task LateFees_AreAddedOnce_ToUnpaidBillsPastTheirDueDate()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s, monthly: 1000m, registration: 0m, late: 10m);
        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, LastMonth, null, s.Fin));                       // due on the 10th of last month
        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, Today.AddDays(5), s.Fin));          // not due yet
        // The second pupil paid last month's bill; the third paid half of it.
        await s.Send(new RecordOverTheCounterPaymentCommand(s.Fin, s.Pupils[1], 1000m, "ETB", PaymentMethod.Cash, "R-1", "k-1"));
        await s.Send(new RecordOverTheCounterPaymentCommand(s.Fin, s.Pupils[2], 400m, "ETB", PaymentMethod.Cash, "R-2", "k-2"));

        var result = await s.Send(new ApplyLateFeesCommand(s.Fin));
        Assert.Equal(2, result.Bills);
        Assert.Equal(100m + 60m, result.Total);

        var again = await s.Send(new ApplyLateFeesCommand(s.Fin));
        Assert.Equal(0, again.Bills);

        var first = await BillsAsync(s, s.Pupils[0]);
        Assert.Equal(1100m, first[0].NetAmountDue.Amount);
        Assert.Equal(100m, first[0].TotalLatePenalties.Amount);
        Assert.Equal(0m, first[1].TotalLatePenalties.Amount);
        var account = await s.Db(db => db.FinancialAccounts.FirstAsync(a => a.StudentId == s.Pupils[0]));
        Assert.Equal(2100m, account.CurrentBalance.Amount);
        Assert.Equal(0m, (await BillsAsync(s, s.Pupils[1]))[0].TotalLatePenalties.Amount);

        var bills = await s.Send(new GetMonthBillsQuery(s.YearId, LastMonth));
        Assert.Equal(3, bills.Count);
        Assert.True(bills.Single(b => b.StudentId == s.Pupils[0]).IsOverdue);
        Assert.False(bills.Single(b => b.StudentId == s.Pupils[1]).IsOverdue);
        Assert.Equal("Grade 7", bills[0].GradeName);
    }

    [Fact]
    public async Task Holds_FollowOverdueFeesOnly_AndLiftWhenTheyArePaid()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s, monthly: 1000m, registration: 0m);
        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, Today.AddDays(5), s.Fin));

        // Nothing is past due: nobody is put on hold, though every pupil owes 1,000.
        Assert.Equal(0, await s.Send(new EvaluateFinancialHoldsCommand(100m)));

        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, LastMonth, null, s.Fin));
        Assert.Equal(3, await s.Send(new EvaluateFinancialHoldsCommand(100m)));
        Assert.True(await s.Db(db => db.Students.Where(x => x.Id == s.Pupils[0]).Select(x => x.HasActiveFinancialHold).FirstAsync()));

        // Paying last month's bill lifts the hold, though this month's bill (not due yet) is still open.
        await s.Send(new RecordOverTheCounterPaymentCommand(s.Fin, s.Pupils[0], 1000m, "ETB", PaymentMethod.Cash, "R-1", "k-1"));
        Assert.False(await s.Db(db => db.Students.Where(x => x.Id == s.Pupils[0]).Select(x => x.HasActiveFinancialHold).FirstAsync()));
        Assert.False(await s.Db(db => db.FinancialHolds.AnyAsync(h => h.StudentId == s.Pupils[0] && h.IsActive)));
        var bills = await BillsAsync(s, s.Pupils[0]);
        Assert.Equal(InvoiceStatus.PaidInFull, bills.Single(b => b.BillingMonth == LastMonth).Status);
        Assert.Equal(InvoiceStatus.Issued, bills.Single(b => b.BillingMonth == ThisMonth).Status);
    }

    [Fact]
    public async Task AWaiver_ForABill_IsTakenOffThatBill_AndCountsAsWaived()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s, monthly: 1000m, registration: 0m);
        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, LastMonth, null, s.Fin));
        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, null, s.Fin));
        var bills = await BillsAsync(s, s.Pupils[0]);
        var thisMonths = bills.Single(b => b.BillingMonth == ThisMonth);

        // A sibling discount on this month's bill goes on that bill, not on the older one.
        await s.Send(new ApplyFeeWaiverCommand(s.Fin, s.Pupils[0], thisMonths.SemesterId, 250m, "ETB", "Sibling discount", null, thisMonths.Id));
        bills = await BillsAsync(s, s.Pupils[0]);
        Assert.Equal(750m, bills.Single(b => b.BillingMonth == ThisMonth).NetAmountDue.Amount);
        Assert.Equal(1000m, bills.Single(b => b.BillingMonth == LastMonth).NetAmountDue.Amount);
        var account = await s.Db(db => db.FinancialAccounts.FirstAsync(a => a.StudentId == s.Pupils[0]));
        Assert.Equal(1750m, account.CurrentBalance.Amount);

        // A full waiver settles the bill.
        await s.Send(new ApplyFeeWaiverCommand(s.Fin, s.Pupils[0], thisMonths.SemesterId, 750m, "ETB", "Scholarship", null, thisMonths.Id));
        Assert.Equal(InvoiceStatus.PaidInFull, (await BillsAsync(s, s.Pupils[0])).Single(b => b.BillingMonth == ThisMonth).Status);

        var revenue = await s.Send(new GetRevenueVsWaiversReportQuery());
        Assert.Equal(1000m, revenue.TotalWaived);
    }

    [Fact]
    public async Task AHold_DoesNotStopAPupilSittingAnExam()
    {
        using var s = await SchoolAsync();
        var sectionId = await s.Db(db => db.CourseSections.Where(x => x.ClassGroupId == s.ClassId && x.CourseId == s.MathCourseId).Select(x => x.Id).FirstAsync());
        var examId = await s.Db(async db =>
        {
            var exam = new Exam(sectionId, "Unit test", "", 30, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(2), 10, 5);
            exam.Publish();
            db.Exams.Add(exam);
            var pupil = await db.Students.FirstAsync(x => x.Id == s.Pupils[0]);
            pupil.SetFinancialHold(true);
            await db.SaveChangesAsync();
            return exam.Id;
        });

        s.User.SignInAsPupil(s.PupilUsers[0], s.Pupils[0]);
        var ex = await Record.ExceptionAsync(() => s.Send(new StartExamSittingCommand(s.Pupils[0], examId)));
        Assert.False(ex?.Message.Contains("Examination Sitting Blocked") ?? false, ex?.Message);
    }

    [Fact]
    public async Task AFamily_SeesEachBillByItsMonth()
    {
        using var s = await SchoolAsync();
        await SetGrade7FeeAsync(s);
        await s.Send(new GenerateMonthlyBillsCommand(s.YearId, ThisMonth, null, s.Fin));

        s.User.SignInAsPupil(s.PupilUsers[0], s.Pupils[0]);
        var invoices = await s.Send(new GetStudentInvoicesQuery(s.Pupils[0]));
        var bill = Assert.Single(invoices);
        Assert.Equal(ThisMonth, bill.BillingMonth);
        Assert.Equal(SchoolFeeRules.MonthLabel(ThisMonth), bill.PeriodLabel);
    }

    // ---------- University: waivers now reach the invoice ----------

    [Fact]
    public async Task AUniversityWaiver_IsTakenOffTheSemesterInvoice()
    {
        using var s = await SchoolAsync(InstitutionMode.University);
        var (studentId, semesterId) = await s.Db(async db =>
        {
            var dept = new Department("CS", "Computing");
            db.Departments.Add(dept);
            var program = new SMS.Domain.Entities.Academics.Program(dept.Id, "BSCS", "BSc CS", DegreeType.Bachelor, 120);
            db.Programs.Add(program);
            var year = new AcademicCalendarYear("2026-2027", Today.AddDays(-30), Today.AddDays(300), true);
            db.AcademicCalendarYears.Add(year);
            var semester = new Semester(year.Id, "Fall 2026", SemesterTerm.Fall, Today.AddDays(-30), Today.AddDays(90),
                DateTime.UtcNow.AddDays(-40), DateTime.UtcNow.AddDays(-20), DateTime.UtcNow.AddDays(-10), DateTime.UtcNow.AddDays(100), true);
            db.Semesters.Add(semester);
            var u = new User("alex@uni.test", "x", "Alex", "Rivera");
            db.Users.Add(u);
            var student = new Student(u.Id, "UNI-1", program.Id, Today.AddYears(-1));
            db.Students.Add(student);
            var account = new FinancialAccount(student.Id, "ACC-UNI-1");
            db.FinancialAccounts.Add(account);
            var invoice = new StudentInvoice(account.Id, student.Id, semester.Id, "INV-TEST-1", Today.AddDays(10));
            invoice.AddLineItem("Tuition", 10, new Money(100m), InvoiceItemType.TuitionCredit);
            invoice.Issue();
            db.StudentInvoices.Add(invoice);
            account.ApplyDebit(invoice.NetAmountDue);
            await db.SaveChangesAsync();
            return (student.Id, semester.Id);
        });

        await s.Send(new ApplyFeeWaiverCommand(s.Fin, studentId, semesterId, 300m, "ETB", "Merit scholarship"));

        var invoice = await s.Db(db => db.StudentInvoices.FirstAsync(i => i.StudentId == studentId));
        Assert.Equal(300m, invoice.TotalDiscounts.Amount);
        Assert.Equal(700m, invoice.NetAmountDue.Amount);
        Assert.Equal(300m, (await s.Send(new GetRevenueVsWaiversReportQuery(semesterId))).TotalWaived);
        Assert.Equal(700m, (await s.Db(db => db.FinancialAccounts.FirstAsync(a => a.StudentId == studentId))).CurrentBalance.Amount);
    }
}
