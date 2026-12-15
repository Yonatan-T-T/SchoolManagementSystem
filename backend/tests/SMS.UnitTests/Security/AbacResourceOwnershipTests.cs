using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.FacultyPortal.Commands;
using SMS.Application.Features.FacultyPortal.Handlers;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.StudentPortal.Handlers;
using Xunit;

namespace SMS.UnitTests.Security;

public class TestCurrentUserService : ICurrentUserService
{
    public Guid? UserId { get; set; }
    public string? Email { get; set; }
    public string? Role { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = [];
    public bool IsAuthenticated { get; set; }
    public bool IsInRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    public Guid? StudentId { get; set; }
    public Guid? FacultyId { get; set; }
    public Guid? DepartmentId { get; set; }
}

public class AbacResourceOwnershipTests
{
    [Fact]
    public async Task Student_CannotRegisterForAnotherStudent_ThrowsForbiddenAccessException()
    {
        Guid studentA_Id = Guid.NewGuid();
        Guid studentB_Id = Guid.NewGuid();

        var currentUser = new TestCurrentUserService
        {
            IsAuthenticated = true,
            Roles = ["Student"],
            StudentId = studentA_Id
        };

        var handler = new StudentCommandHandlers(null!, currentUser);
        var command = new RegisterCoursesCommand(studentB_Id, [Guid.NewGuid()]);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(command, CancellationToken.None));
    }

    [Fact]
    public async Task Student_CannotDropCourseForAnotherStudent_ThrowsForbiddenAccessException()
    {
        Guid studentA_Id = Guid.NewGuid();
        Guid studentB_Id = Guid.NewGuid();

        var currentUser = new TestCurrentUserService
        {
            IsAuthenticated = true,
            Roles = ["Student"],
            StudentId = studentA_Id
        };

        var handler = new StudentCommandHandlers(null!, currentUser);
        var command = new DropCourseCommand(studentB_Id, Guid.NewGuid(), "Need to drop");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(command, CancellationToken.None));
    }

    [Fact]
    public async Task Student_CannotStartExamForAnotherStudent_ThrowsForbiddenAccessException()
    {
        Guid studentA_Id = Guid.NewGuid();
        Guid studentB_Id = Guid.NewGuid();

        var currentUser = new TestCurrentUserService
        {
            IsAuthenticated = true,
            Roles = ["Student"],
            StudentId = studentA_Id
        };

        var handler = new StudentCommandHandlers(null!, currentUser);
        var command = new StartExamSittingCommand(studentB_Id, Guid.NewGuid());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(command, CancellationToken.None));
    }

    [Fact]
    public async Task Teacher_CannotActAsAnotherFacultyMember_ThrowsForbiddenAccessException()
    {
        Guid teacherA_Id = Guid.NewGuid();
        Guid teacherB_Id = Guid.NewGuid();

        var currentUser = new TestCurrentUserService
        {
            IsAuthenticated = true,
            Roles = ["Teacher"],
            FacultyId = teacherA_Id
        };

        var handler = new FacultyCommandHandlers(null!, currentUser);
        var command = new UploadCourseMaterialCommand(
            teacherB_Id, // Trying to upload pretending to be Teacher B
            Guid.NewGuid(),
            "Week 1 Slides",
            "Notes",
            1,
            "slides.pdf",
            "/storage/slides.pdf",
            1024,
            "application/pdf");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(command, CancellationToken.None));
    }
}
