using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.DegreeAudit;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.TransferCredit;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class TransferCreditTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private static Task<Guid> Submit(TestHarness h, Scenario sc, int credits = 3) =>
        Send(h, new SubmitTransferCreditCommand(sc.StudentId, "State College", "CSC-110", "Programming I", credits, "A", null));

    [Fact]
    public async Task MappedTransferCredit_SatisfiesTheRequirement_AndAddsCredits()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            (await db.Programs.FirstAsync(p => p.Id == sc.ProgramId)).Update("B.Sc. CS", DegreeType.Bachelor, 6, 0m);
            await db.SaveChangesAsync();
        }
        await Send(h, new SetProgramRequirementsCommand(sc.ProgramId, new() { sc.CourseId }));
        var id = await Submit(h, sc);

        await Send(h, new ReviewTransferCreditCommand(id, Guid.NewGuid(), true, sc.CourseId, 3, "Equivalent"));

        var audit = await Send(h, new GetDegreeAuditQuery(sc.StudentId));
        var req = audit.RequiredCourses.Single();
        Assert.Equal("Satisfied", req.Status);
        Assert.Equal("TR", req.Grade);
        Assert.Equal(3, audit.CreditsEarned);
        Assert.Equal(3, audit.TransferCredits);
    }

    [Fact]
    public async Task MappedTransferCredit_CountsAsAPrerequisite()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        Guid course2;
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            course2 = (await db.CourseSections.FirstAsync(x => x.Id == sc.Section2Id)).CourseId;
            db.Set<CoursePrerequisite>().Add(new CoursePrerequisite(course2, sc.CourseId, "C"));
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new RegisterCoursesCommand(sc.StudentId, new() { sc.Section2Id })));

        var id = await Submit(h, sc);
        await Send(h, new ReviewTransferCreditCommand(id, Guid.NewGuid(), true, sc.CourseId, 3, null));
        await Send(h, new RegisterCoursesCommand(sc.StudentId, new() { sc.Section2Id }));
    }

    [Fact]
    public async Task UnmappedTransferCredit_CountsAsElectiveCredits()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Submit(h, sc, 4);
        await Send(h, new ReviewTransferCreditCommand(id, Guid.NewGuid(), true, null, 4, null));
        Assert.Equal(4, (await Send(h, new GetDegreeAuditQuery(sc.StudentId))).CreditsEarned);
    }

    [Fact]
    public async Task Cap_Duplicates_AndReasonlessRejectionAreRefused()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(); // program needs 120 credits => cap 60 (validator limits one award to 30)
        var a = await Submit(h, sc, 30);
        var b = await Submit(h, sc, 30);
        var c = await Submit(h, sc, 3);
        await Send(h, new ReviewTransferCreditCommand(a, Guid.NewGuid(), true, null, 30, null));
        await Send(h, new ReviewTransferCreditCommand(b, Guid.NewGuid(), true, null, 30, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ReviewTransferCreditCommand(c, Guid.NewGuid(), true, null, 3, null)));
        await Assert.ThrowsAnyAsync<Exception>(() => Send(h, new ReviewTransferCreditCommand(c, Guid.NewGuid(), false, null, 0, null)));
        await Send(h, new ReviewTransferCreditCommand(c, Guid.NewGuid(), false, null, 0, "Course not equivalent"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ReviewTransferCreditCommand(c, Guid.NewGuid(), true, null, 3, null)));
        Assert.Equal(3, (await Send(h, new ListTransferCreditsQuery(null))).Items.Count);
    }

    [Fact]
    public async Task SameCourse_CannotBeGrantedTwice()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var a = await Submit(h, sc);
        var b = await Submit(h, sc);
        await Send(h, new ReviewTransferCreditCommand(a, Guid.NewGuid(), true, sc.CourseId, 3, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new ReviewTransferCreditCommand(b, Guid.NewGuid(), true, sc.CourseId, 3, null)));
    }
}
