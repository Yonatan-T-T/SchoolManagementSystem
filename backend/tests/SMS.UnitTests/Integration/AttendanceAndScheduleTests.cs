using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Attendance;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class AttendanceAndScheduleTests
{
    private static async Task<(TestHarness h, Scenario sc)> WithInstructorAndEnrollment()
    {
        var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            (await db.CourseSections.FirstAsync(x => x.Id == sc.SectionId)).AssignInstructor(sc.UserId); // reuse the seeded user as instructor
            await db.SaveChangesAsync();
            var reg = await s.ServiceProvider.GetRequiredService<IMediator>().Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));
            Assert.True(reg.Success);
        }
        return (h, sc);
    }

    [Fact]
    public async Task Instructor_MarksAttendance_StudentSeesSummary_AndIsNotifiedOfAbsence()
    {
        var (h, sc) = await WithInstructorAndEnrollment();
        using var _h = h;
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        using (var s = h.NewScope())
        {
            var m = s.ServiceProvider.GetRequiredService<IMediator>();
            await m.Send(new SaveAttendanceCommand(sc.UserId, sc.SectionId, day, new() { new(sc.StudentId, AttendanceStatus.Absent, null) }));
            await m.Send(new SaveAttendanceCommand(sc.UserId, sc.SectionId, day.AddDays(-7), new() { new(sc.StudentId, AttendanceStatus.Present, null) }));
            // Re-marking the same session updates it rather than duplicating.
            await m.Send(new SaveAttendanceCommand(sc.UserId, sc.SectionId, day, new() { new(sc.StudentId, AttendanceStatus.Absent, "no show") }));
        }
        using var s2 = h.NewScope();
        var mediator = s2.ServiceProvider.GetRequiredService<IMediator>();
        var summary = Assert.Single(await mediator.Send(new GetStudentAttendanceQuery(sc.StudentId)));
        Assert.Equal(2, summary.SessionsRecorded);
        Assert.Equal(50.0, summary.AttendancePercentage);
        var sheet = await mediator.Send(new GetAttendanceSheetQuery(sc.UserId, sc.SectionId, day));
        Assert.Equal(AttendanceStatus.Absent, Assert.Single(sheet.Roster).Status);
        // Notified once for the new absence, not again for the re-mark.
        var db = s2.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.Single(db.Notifications.Where(n => n.UserId == sc.UserId && n.Title == "Marked absent"));
    }

    [Fact]
    public async Task OnlyTheSectionInstructor_CanTakeAttendance_AndOnlyForEnrolledStudents()
    {
        var (h, sc) = await WithInstructorAndEnrollment();
        using var _h = h;
        using var s = h.NewScope();
        var m = s.ServiceProvider.GetRequiredService<IMediator>();
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new SaveAttendanceCommand(Guid.NewGuid(), sc.SectionId, day, new() { new(sc.StudentId, AttendanceStatus.Present, null) })));
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new SaveAttendanceCommand(sc.UserId, sc.SectionId, day, new() { new(Guid.NewGuid(), AttendanceStatus.Present, null) })));
        await Assert.ThrowsAnyAsync<Exception>(() => m.Send(new SaveAttendanceCommand(sc.UserId, sc.SectionId, day.AddDays(5), new() { new(sc.StudentId, AttendanceStatus.Present, null) })));
    }

    [Fact]
    public async Task CreatingASection_RejectsRoomAndInstructorDoubleBooking()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(); // section 01 of CS101: room R1, Monday 09:00-10:30
        using var s = h.NewScope();
        var m = s.ServiceProvider.GetRequiredService<IMediator>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new CreateCourseSectionCommand(
            sc.CourseId, sc.SemesterId, "02", "r1", ScheduleDays.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0), 20)));

        // Different room and day is fine.
        await m.Send(new CreateCourseSectionCommand(sc.CourseId, sc.SemesterId, "03", "R9", ScheduleDays.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0), 20));
        await m.Send(new CreateCourseSectionCommand(sc.CourseId, sc.SemesterId, "04", "R1", ScheduleDays.Monday, new TimeOnly(10, 30), new TimeOnly(12, 0), 20)); // back-to-back is not an overlap
    }
}
