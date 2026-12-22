using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Common.Security;
using SMS.Application.Features.Auth;
using SMS.Application.Features.Auth.Commands;
using SMS.Application.Features.Auth.DTOs;
using SMS.Application.Features.Classes;
using SMS.Application.Features.Institution;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.SchoolAccounts;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

/// <summary>K-12 phase E: pupils sign in by student ID, guardians by phone, the school office prints sign-in slips.</summary>
public class SchoolSignInTests
{
    private sealed class SwitchableUser : ICurrentUserService
    {
        private string[] _roles = { "Registrar" };
        public Guid? UserId { get; private set; } = Guid.NewGuid();
        public Guid? StudentId => null;
        public void SignInAs(Guid? userId, params string[] roles) { UserId = userId; _roles = roles; }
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

    private const string HanaPassword = "Hana-Own-Password-1";

    /// <summary>A school (KG 1 to Grade 8, pupils sign in from Grade 7): Hana in 7A with a password and no email, Kidus in KG 1, a registrar and a teacher.</summary>
    private sealed record School(TestHarness H, SwitchableUser User, Guid Registrar, Guid Teacher, Guid ClassId, Guid Hana, Guid HanaUser, Guid Kidus, Guid KidusUser, Guid YearId, Guid Grade7Id)
        : IDisposable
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
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var registrarRole = new Role(UserRoleType.Registrar, "Registrar");
        var teacherRole = new Role(UserRoleType.Teacher, "Teacher");
        var studentRole = new Role(UserRoleType.Student, "Student");
        var guardianRole = new Role(UserRoleType.Guardian, "Guardian");
        db.Roles.AddRange(registrarRole, teacherRole, studentRole, guardianRole);
        var registrar = new User("yared@school.test", hasher.HashPassword("Registrar-Password-1"), "Yared", "Mekonnen");
        var teacher = new User("meron@school.test", hasher.HashPassword("Teacher-Password-1"), "Meron", "Bekele", "+251911000301");
        db.Users.AddRange(registrar, teacher);
        db.UserRoles.AddRange(new UserRole(registrar.Id, registrarRole.Id), new UserRole(teacher.Id, teacherRole.Id));
        await db.SaveChangesAsync();
        if (mode != InstitutionMode.K12)
            return new School(h, user, registrar.Id, teacher.Id, default, default, default, default, default, default, default);

        user.SignInAs(registrar.Id, "Registrar");
        await m.Send(new SetUpGradesCommand(-2, 8));
        var yearId = await m.Send(new SetUpSchoolYearCommand("2026/27", Today.AddDays(-30), Today.AddDays(60), Today.AddDays(70), Today.AddDays(200), MakeCurrent: true));
        var grade7 = await db.Programs.FirstAsync(p => p.GradeOrder == 7);
        var kg1 = await db.Programs.FirstAsync(p => p.GradeOrder == -2);

        var hanaUser = new User(null, hasher.HashPassword(HanaPassword), "Hana", "Tesfaye");
        var kidusUser = new User(null, hasher.HashPassword("Kidus-Password-1"), "Kidus", "Alemu");
        db.Users.AddRange(hanaUser, kidusUser);
        db.UserRoles.AddRange(new UserRole(hanaUser.Id, studentRole.Id), new UserRole(kidusUser.Id, studentRole.Id));
        var hana = new Student(hanaUser.Id, "STU-2026-0701", grade7.Id, Today.AddYears(-1));
        var kidus = new Student(kidusUser.Id, "STU-2026-0702", kg1.Id, Today.AddYears(-1));
        db.Students.AddRange(hana, kidus);
        await db.SaveChangesAsync();

        var classId = await m.Send(new CreateClassGroupCommand(yearId, grade7.Id, "A", "Room 1", 40, null));
        await m.Send(new PlacePupilsCommand(classId, new List<Guid> { hana.Id }));
        return new School(h, user, registrar.Id, teacher.Id, classId, hana.Id, hanaUser.Id, kidus.Id, kidusUser.Id, yearId, grade7.Id);
    }

    private static Task<AuthResultDto> Login(School s, string login, string password) => s.Send(new LoginCommand(login, password));

    // ---------- Sign-in names ----------

    [Theory]
    [InlineData("0911 22 33 44", "+251911223344")]
    [InlineData("911223344", "+251911223344")]
    [InlineData("+251-911-223344", "+251911223344")]
    [InlineData("251911223344", "+251911223344")]
    [InlineData("00251 911 223344", "+251911223344")]
    [InlineData("0711223344", "+251711223344")]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    [InlineData("12345", null)]
    [InlineData("2519112233", null)]
    [InlineData("call me", null)]
    public void PhoneNumbers_AreReadInEveryCommonFormat(string raw, string? expected) =>
        Assert.Equal(expected, SignInNames.NormalizePhone(raw));

    [Fact]
    public void OneTimePasswords_AreReadable_AndCheckedWithoutTheDash()
    {
        var otp = SignInSlips.NewOneTimePassword();
        Assert.Matches("^[A-HJKMNP-Z2-9]{5}-[A-HJKMNP-Z2-9]{5}$", otp);
        Assert.Equal(otp.Replace("-", ""), SignInNames.NormalizeOneTimePassword(" " + otp.ToLowerInvariant().Replace("-", " - ") + " "));
    }

    [Fact]
    public void RepliesWithSecrets_AreNeverKeptForReplay()
    {
        Assert.True(IdempotencyPolicy.IsNeverStored("/api/school-accounts/slips"));
        Assert.True(IdempotencyPolicy.IsNeverStored("/api/auth/login"));
        Assert.False(IdempotencyPolicy.IsNeverStored("/api/cashier/payments/record"));
    }

    // ---------- Gates ----------

    [Fact]
    public async Task AUniversity_RefusesTheSchoolOfficeSignInTools()
    {
        using var s = await SchoolAsync(InstitutionMode.University);
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new GetClassAccountsQuery(id)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new AddGuardianCommand(id, "A", "B", "Mother", "0911223344", null, id)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new IssueSignInSlipsCommand(new List<Guid> { id })));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => s.Send(new RemoveGuardianCommand(id, id)));
    }

    [Fact]
    public async Task AUniversity_StillNeedsAnEmailToAdmitAStudent()
    {
        using var s = await SchoolAsync(InstitutionMode.University);
        await Assert.ThrowsAsync<ValidationException>(() =>
            s.Send(new AdmitStudentCommand("Alex", "Rivera", null, null, null, null, Guid.NewGuid(), Today)));
    }

    // ---------- Pupils ----------

    [Fact]
    public async Task APupil_SignsInWithTheirStudentId_WithoutAnEmail()
    {
        using var s = await SchoolAsync();
        var r = (await Login(s, "stu-2026-0701", HanaPassword));
        Assert.False(string.IsNullOrEmpty(r.AccessToken));
        Assert.Null(r.User!.Email);
        Assert.Equal(s.Hana, r.User.StudentId);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new LoginCommand("STU-2026-0701", "wrong-password-1")));
    }

    [Fact]
    public async Task APupilBelowTheSignInGrade_IsRefused_AtSignInAndAtRefresh()
    {
        using var s = await SchoolAsync();
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new LoginCommand("STU-2026-0702", "Kidus-Password-1")));
        Assert.Contains("Grade 7", ex.Message);
        // A wrong password gets the usual message, so the rule does not reveal accounts.
        var wrong = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new LoginCommand("STU-2026-0702", "nope-nope-nope")));
        Assert.DoesNotContain("Grade", wrong.Message);

        // Hana is signed in; then the school raises the sign-in grade to 8, which ends her session at the next refresh.
        var r = (await Login(s, "STU-2026-0701", HanaPassword));
        s.User.SignInAs(Guid.NewGuid(), "SuperAdmin");
        await s.Send(new UpdateInstitutionSettingsCommand(InstitutionMode.K12, "Demo School", 8, 50m, true, false, true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new RefreshTokenCommand(r.RawRefreshToken!)));
    }

    [Fact]
    public async Task ASchoolAdmitsAPupil_WithoutEmailOrPassword()
    {
        using var s = await SchoolAsync();
        var pupil = await s.Send(new AdmitStudentCommand("Liya", "Bekele", null, null, null, null, s.Grade7Id, Today));
        Assert.Null(pupil.Email);
        var slip = Assert.Single(await s.Send(new IssueSignInSlipsCommand(new List<Guid> { pupil.UserId })));
        Assert.Equal(new[] { pupil.StudentIdNumber }, slip.SignInNames);
        Assert.True((await Login(s, pupil.StudentIdNumber, slip.OneTimePassword)).RequiresPasswordChange);
    }

    // ---------- Sign-in slips ----------

    [Fact]
    public async Task ASlip_ReplacesThePassword_GivesNoAccessUntilTheOwnPasswordIsChosen()
    {
        using var s = await SchoolAsync();
        var first = (await Login(s, "STU-2026-0701", HanaPassword));

        var slip = Assert.Single(await s.Send(new IssueSignInSlipsCommand(new List<Guid> { s.HanaUser })));
        Assert.Equal("Pupil", slip.Role);
        Assert.Equal("Grade 7 A", slip.Detail);
        Assert.Equal(Today.AddDays(14), slip.ExpiresOn);

        // The old password and the old session stop working.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new LoginCommand("STU-2026-0701", HanaPassword)));
        await Assert.ThrowsAnyAsync<Exception>(() => s.Send(new RefreshTokenCommand(first.RawRefreshToken!)));

        // The one-time password gives no token, typed with or without the dash, in any case.
        var r = (await Login(s, "STU-2026-0701", slip.OneTimePassword.ToLowerInvariant().Replace("-", "")));
        Assert.True(r.RequiresPasswordChange);
        Assert.Null(r.AccessToken);
        Assert.Null(r.RawRefreshToken);

        await Assert.ThrowsAsync<ValidationException>(() => s.Send(new CompleteFirstSignInCommand("STU-2026-0701", slip.OneTimePassword, "short")));
        Assert.True(await s.Send(new CompleteFirstSignInCommand("STU-2026-0701", slip.OneTimePassword, "Hana-New-Password-2")));

        var signedIn = (await Login(s, "STU-2026-0701", "Hana-New-Password-2"));
        Assert.False(string.IsNullOrEmpty(signedIn.AccessToken));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new LoginCommand("STU-2026-0701", slip.OneTimePassword)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new CompleteFirstSignInCommand("STU-2026-0701", slip.OneTimePassword, "Another-Password-3")));
    }

    [Fact]
    public async Task AnExpiredSlip_IsRefused_WithAClearMessage()
    {
        using var s = await SchoolAsync();
        var slip = Assert.Single(await s.Send(new IssueSignInSlipsCommand(new List<Guid> { s.HanaUser })));
        await s.Db(async db =>
        {
            var u = await db.Users.FirstAsync(x => x.Id == s.HanaUser);
            db.Entry(u).Property(nameof(User.TemporaryPasswordExpiresAtUtc)).CurrentValue = DateTime.UtcNow.AddMinutes(-1);
            return await db.SaveChangesAsync();
        });
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new LoginCommand("STU-2026-0701", slip.OneTimePassword)));
        Assert.Contains("expired", ex.Message);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Send(new CompleteFirstSignInCommand("STU-2026-0701", slip.OneTimePassword, "Hana-New-Password-2")));

        var accounts = await s.Send(new GetClassAccountsQuery(s.ClassId));
        Assert.Equal("SlipExpired", accounts.Pupils.Single().Status);
    }

    [Fact]
    public async Task TheSchoolOffice_CannotResetAStaffPassword_OrGiveAYoungPupilASignIn()
    {
        using var s = await SchoolAsync();
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Send(new IssueSignInSlipsCommand(new List<Guid> { s.Teacher })));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Send(new IssueSignInSlipsCommand(new List<Guid> { s.HanaUser, s.Registrar })));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => s.Send(new IssueSignInSlipsCommand(new List<Guid> { s.KidusUser })));
        Assert.Contains("guardian", ex.Message);
        // Nothing was changed by the refused request.
        Assert.False(string.IsNullOrEmpty((await Login(s, "STU-2026-0701", HanaPassword)).AccessToken));
    }

    // ---------- Guardians ----------

    [Fact]
    public async Task AGuardianAddedByTheSchool_SignsInWithTheirPhone_InAnyFormat()
    {
        using var s = await SchoolAsync();
        var added = await s.Send(new AddGuardianCommand(s.Kidus, "Tesfaye", "Alemu", "Father", "0911 22 33 44", null, s.Registrar));
        Assert.True(added.NewAccount);
        var slip = added.Slip!;
        Assert.Equal("Guardian", slip.Role);
        Assert.Equal("Guardian of Kidus Alemu", slip.Detail);
        Assert.Equal(new[] { "+251911223344" }, slip.SignInNames);

        Assert.True((await Login(s, "+251-911-223344", slip.OneTimePassword)).RequiresPasswordChange);
        Assert.True(await s.Send(new CompleteFirstSignInCommand("911223344", slip.OneTimePassword, "Tesfaye-Password-1")));
        var r = (await Login(s, "0911223344", "Tesfaye-Password-1"));
        Assert.False(string.IsNullOrEmpty(r.AccessToken));
        Assert.Null(r.User!.Email);
        Assert.Contains("Guardian", r.User.Roles);

        // The guardian sees Kidus, although Kidus has no sign-in of his own.
        var link = await s.Db(db => db.GuardianLinks.SingleAsync(l => l.GuardianUserId == added.GuardianUserId));
        Assert.Equal(s.Kidus, link.StudentId);
    }

    [Fact]
    public async Task AnExistingGuardian_IsLinkedToASibling_WithoutANewPassword()
    {
        using var s = await SchoolAsync();
        var first = await s.Send(new AddGuardianCommand(s.Kidus, "Tesfaye", "Alemu", "Father", "0911223344", null, s.Registrar));
        await s.Send(new CompleteFirstSignInCommand("0911223344", first.Slip!.OneTimePassword, "Tesfaye-Password-1"));

        var second = await s.Send(new AddGuardianCommand(s.Hana, "Tesfaye", "Alemu", "Father", "+251 911 22 33 44", "tesfaye@example.com", s.Registrar));
        Assert.False(second.NewAccount);
        Assert.Null(second.Slip);
        Assert.Equal(first.GuardianUserId, second.GuardianUserId);
        // His password still works, and the email given now is a second sign-in name.
        Assert.False(string.IsNullOrEmpty((await Login(s, "tesfaye@example.com", "Tesfaye-Password-1")).AccessToken));

        var accounts = await s.Send(new GetClassAccountsQuery(s.ClassId));
        var g = accounts.Pupils.Single().Guardians.Single();
        Assert.Equal("+251911223344", g.Phone);
        Assert.Equal("Active", g.Status);
        Assert.True(accounts.PupilsCanSignIn);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            s.Send(new AddGuardianCommand(s.Hana, "Tesfaye", "Alemu", "Father", "0911223344", null, s.Registrar)));
    }

    [Fact]
    public async Task AStaffOrPupilAccount_IsNeverTurnedIntoAGuardian()
    {
        using var s = await SchoolAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            s.Send(new AddGuardianCommand(s.Hana, "Meron", "Bekele", "Aunt", null, "meron@school.test", s.Registrar)));
        // A guardian needs a phone number or an email.
        await Assert.ThrowsAsync<ValidationException>(() =>
            s.Send(new AddGuardianCommand(s.Hana, "No", "Contact", "Uncle", null, null, s.Registrar)));
        await Assert.ThrowsAsync<ValidationException>(() =>
            s.Send(new AddGuardianCommand(s.Hana, "Bad", "Phone", "Uncle", "12345", null, s.Registrar)));
    }

    [Fact]
    public async Task RemovingAGuardian_EndsTheirAccessToThatPupil()
    {
        using var s = await SchoolAsync();
        var added = await s.Send(new AddGuardianCommand(s.Hana, "Almaz", "Kebede", "Mother", "0922000000", null, s.Registrar));
        await s.Send(new RemoveGuardianCommand(s.Hana, added.LinkId));
        Assert.False(await s.Db(db => db.GuardianLinks.AnyAsync(l => l.Id == added.LinkId && l.IsActive)));
        Assert.Empty((await s.Send(new GetClassAccountsQuery(s.ClassId))).Pupils.Single().Guardians);
    }
}
