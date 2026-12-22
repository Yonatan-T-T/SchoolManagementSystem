using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace SMS.UnitTests.Integration;

/// <summary>
/// Real EF Core model + real MediatR pipeline (including domain-event dispatch) on in-memory SQLite.
/// </summary>
public sealed class TestHarness : IDisposable
{
    private readonly SqliteConnection _connection;
    public ServiceProvider Services { get; }

    public TestHarness(Guid? currentUserId = null, Guid? currentStudentId = null, params string[] roles)
        : this(null, currentUserId, currentStudentId, roles) { }

    public TestHarness(Action<IServiceCollection> configure)
        : this(configure, null, null, Array.Empty<string>()) { }

    private TestHarness(Action<IServiceCollection>? configure, Guid? currentUserId, Guid? currentStudentId, string[] roles)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddDbContext<SMSDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<ISMSDbContext>(sp => sp.GetRequiredService<SMSDbContext>());
        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
        services.AddSingleton<ITotpService, TotpService>();
        // Real AES-GCM column encryption, as in production.
        services.AddSingleton<ISensitiveDataProtector>(new AesSensitiveDataProtector("unit-test-data-protection-key-0123456789"));
        services.AddSingleton<IOptions<DocumentSigningSettings>>(Options.Create(new DocumentSigningSettings()));
        services.AddSingleton<IDocumentSigner, DocumentSigner>();
        services.AddSingleton<IOptions<JwtSettings>>(Options.Create(new JwtSettings
        {
            SecretKey = "unit-test-signing-key-unit-test-signing-key-1234",
            Issuer = "test",
            Audience = "test"
        }));
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUser(currentUserId, currentStudentId, roles));

        services.AddScoped<IAccountMailer, NullMailer>();
        services.AddSingleton<SMS.Application.Features.OnlinePayments.IPaymentGateway>(SMS.Infrastructure.Services.SimulatedPaymentGateway.WithMode("Simulated"));
        configure?.Invoke(services);
        Services = services.BuildServiceProvider();

        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SMSDbContext>().Database.EnsureCreated();
    }

    public IServiceScope NewScope() => Services.CreateScope();

    public void Dispose()
    {
        Services.Dispose();
        _connection.Dispose();
    }

    /// <summary>Seeds one program/course/section/semester/student; returns the ids tests need.</summary>
    public async Task<Scenario> SeedScenarioAsync(bool withFeeStructure = true, decimal perCreditRate = 400m)
    {
        using var scope = NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var dept = new Department("CS", "Computer Science");
        db.Departments.Add(dept);
        var program = new Program(dept.Id, "BSC", "B.Sc. CS", DegreeType.Bachelor, 120);
        db.Programs.Add(program);

        var year = new AcademicCalendarYear("2026-2027", new DateOnly(2026, 9, 1), new DateOnly(2027, 6, 30), true);
        db.AcademicCalendarYears.Add(year);

        var now = DateTime.UtcNow;
        var semester = new Semester(year.Id, "Fall", SemesterTerm.Fall,
            DateOnly.FromDateTime(now.AddDays(10)), DateOnly.FromDateTime(now.AddDays(120)),
            now.AddDays(-5), now.AddDays(5), now.AddDays(15), now.AddDays(130), true);
        db.Semesters.Add(semester);

        var course = new Course(dept.Id, "CS101", "Intro", "Intro course", 3, 3, 0);
        var course2 = new Course(dept.Id, "CS102", "Intro 2", "Second course", 3, 3, 0);
        db.Courses.AddRange(course, course2);

        var section = new CourseSection(course.Id, semester.Id, "01", "R1", ScheduleDays.Monday,
            new TimeOnly(9, 0), new TimeOnly(10, 30), 30);
        var section2 = new CourseSection(course2.Id, semester.Id, "01", "R2", ScheduleDays.Tuesday,
            new TimeOnly(9, 0), new TimeOnly(10, 30), 30);
        db.CourseSections.AddRange(section, section2);

        var user = new User("student@test.edu", hasher.HashPassword("Student@1234!"), "Test", "Student");
        db.Users.Add(user);
        var student = new Student(user.Id, "STU-1", program.Id, DateOnly.FromDateTime(now.AddYears(-1)), semester.Id);
        db.Students.Add(student);

        if (withFeeStructure)
        {
            db.FeeStructures.Add(new FeeStructure(program.Id, year.Id, Money.From(perCreditRate), Money.From(50m), Money.From(25m)));
        }

        await db.SaveChangesAsync();
        return new Scenario(user.Id, student.Id, program.Id, semester.Id, section.Id, section2.Id, course.Id);
    }
}

public record Scenario(Guid UserId, Guid StudentId, Guid ProgramId, Guid SemesterId, Guid SectionId, Guid Section2Id, Guid CourseId);

public sealed class NullMailer : IAccountMailer
{
    public Task SendPasswordResetAsync(string toEmail, string recipientName, string rawToken, CancellationToken ct = default) => Task.CompletedTask;
}

public sealed class FakeCurrentUser : ICurrentUserService
{
    private readonly string[] _roles;
    public FakeCurrentUser(Guid? userId, Guid? studentId, string[] roles)
    {
        UserId = userId;
        StudentId = studentId;
        _roles = roles;
    }

    public Guid? UserId { get; }
    public string? Email => null;
    public string? Role => _roles.FirstOrDefault();
    public string? IpAddress => "127.0.0.1";
    public string? UserAgent => "tests";
    public IReadOnlyList<string> Roles => _roles;
    public bool IsAuthenticated => UserId.HasValue;
    public bool IsInRole(string role) => _roles.Contains(role, StringComparer.OrdinalIgnoreCase);
    public Guid? StudentId { get; }
    public Guid? FacultyId => null;
    public Guid? DepartmentId => null;
}
