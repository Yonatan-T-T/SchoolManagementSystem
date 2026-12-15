using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.FacultyPortal.Commands;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class LeaveTests
{
    [Fact]
    public async Task Leave_RoutesToTheInstructorsOwnDepartment_EvenIfAnotherIsSupplied()
    {
        var me = Guid.NewGuid();
        using var h = new TestHarness(me, null, "Teacher");
        var sc = await h.SeedScenarioAsync();
        Guid myDept;
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            myDept = (await db.Departments.FirstAsync()).Id;
            var hasher = s.ServiceProvider.GetRequiredService<SMS.Application.Common.Interfaces.IPasswordHasher>();
            db.Users.Add(new SMS.Domain.Entities.Security.User(me, "t@test.edu", hasher.HashPassword("x-Password-123"), "T", "Teacher"));
            await db.SaveChangesAsync();
            db.FacultyProfiles.Add(new FacultyProfile(me, myDept, "Lecturer", "A1"));
            await db.SaveChangesAsync();
        }

        Guid id;
        using (var s = h.NewScope())
            id = await s.ServiceProvider.GetRequiredService<IMediator>().Send(new SubmitFacultyLeaveRequestCommand(
                me, Guid.Empty, LeaveType.Annual, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(12)), "Family event"));

        using var s2 = h.NewScope();
        var leave = await s2.ServiceProvider.GetRequiredService<SMSDbContext>().FacultyLeaveRequests.SingleAsync(l => l.Id == id);
        Assert.Equal(myDept, leave.DepartmentId);
    }
}
