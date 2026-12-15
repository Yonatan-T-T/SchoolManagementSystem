using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Features.Discipline;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Students;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class DisciplineTests
{
    private static readonly Guid Teacher = Guid.NewGuid(), Dean = Guid.NewGuid(), Vp = Guid.NewGuid();
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private static Task<Guid> Report(TestHarness h, Scenario sc) =>
        Send(h, new ReportIncidentCommand(Teacher, sc.StudentId, Today.AddDays(-1), IncidentCategory.AcademicIntegrity, "Copied answers during the midterm exam."));

    private static Task Suspend(TestHarness h, Guid id, DateOnly start, DateOnly end) =>
        Send(h, new DecideIncidentCommand(Dean, id, false, Sanction.Suspension, "Second offence.", start, end));

    private static async Task<string?> TryRegister(TestHarness h, Scenario sc)
    {
        try { await Send(h, new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId })); return null; }
        catch (InvalidOperationException e) { return e.Message; }
    }

    [Fact]
    public async Task Report_NotifiesTheStudent_WhoCanRespondBeforeTheDecision()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Report(h, sc);

        var mine = await Send(h, new ListMyIncidentsQuery(sc.StudentId));
        Assert.Single(mine);
        Assert.True(mine[0].CanRespond);
        await Send(h, new AddStatementCommand(sc.StudentId, id, "I was checking the formula sheet I was allowed."));
        Assert.Contains("formula", (await Send(h, new ListMyIncidentsQuery(sc.StudentId)))[0].StudentStatement);

        using (var s = h.NewScope())
            Assert.Contains(await s.ServiceProvider.GetRequiredService<SMSDbContext>().Notifications.ToListAsync(), n => n.UserId == sc.UserId && n.Title.Contains("conduct report"));

        await Suspend(h, id, Today, Today.AddDays(30));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new AddStatementCommand(sc.StudentId, id, "Too late")));
    }

    [Fact]
    public async Task ReporterCannotDecide_AndSuspensionNeedsDates()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Report(h, sc);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new DecideIncidentCommand(Teacher, id, false, Sanction.Warning, "Warned.", null, null)));
        await Assert.ThrowsAsync<ArgumentException>(() => Send(h, new DecideIncidentCommand(Dean, id, false, Sanction.Suspension, "Out.", null, null)));
        await Assert.ThrowsAsync<SMS.Application.Common.Exceptions.ValidationException>(() => Send(h, new DecideIncidentCommand(Dean, id, false, Sanction.Warning, null, null, null)));
    }

    [Fact]
    public async Task ActiveSuspension_BlocksRegistration_ButAFutureOrPastOneDoesNot()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Report(h, sc);
        await Suspend(h, id, Today.AddDays(-2), Today.AddDays(5));
        Assert.Contains("suspended until", await TryRegister(h, sc));

        using var h2 = new TestHarness();
        var sc2 = await h2.SeedScenarioAsync();
        var id2 = await Report(h2, sc2);
        await Suspend(h2, id2, Today.AddDays(-20), Today.AddDays(-10)); // already served
        Assert.Null(await TryRegister(h2, sc2));
    }

    [Fact]
    public async Task Warning_DoesNotBlock_AndExpulsionDoes()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Send(h, new DecideIncidentCommand(Dean, await Report(h, sc), false, Sanction.Warning, "Warned.", null, null));
        using (var s1 = h.NewScope())
            Assert.Null(await DisciplineRules.RegistrationBlockAsync(s1.ServiceProvider.GetRequiredService<SMSDbContext>(), sc.StudentId, default));

        await Send(h, new DecideIncidentCommand(Dean, await Report(h, sc), false, Sanction.Expulsion, "Severe.", null, null));
        Assert.Contains("disciplinary decision", await TryRegister(h, sc));
    }

    [Fact]
    public async Task Appeal_GoesToSomeoneElse_AndOverturningLiftsTheBlock()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Report(h, sc);
        await Suspend(h, id, Today, Today.AddDays(60));

        var mine = (await Send(h, new ListMyIncidentsQuery(sc.StudentId)))[0];
        Assert.True(mine.CanAppeal);
        await Send(h, new AppealIncidentCommand(sc.StudentId, id, "The exam rules allowed formula sheets."));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new AppealIncidentCommand(sc.StudentId, id, "Appealing again.....")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new DecideAppealCommand(Dean, id, false, "Mine to review?"))); // original decider
        Assert.NotNull(await TryRegister(h, sc)); // the sanction stays in force while the appeal is open
    }

    [Fact]
    public async Task OverturnedAppeal_LiftsTheSuspension_UpheldKeepsIt()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Report(h, sc);
        await Suspend(h, id, Today, Today.AddDays(60));
        await Send(h, new AppealIncidentCommand(sc.StudentId, id, "The exam rules allowed formula sheets."));
        await Send(h, new DecideAppealCommand(Vp, id, false, "Evidence does not support the finding."));
        Assert.Null(await TryRegister(h, sc));
        Assert.Equal("Overturned", (await Send(h, new ListMyIncidentsQuery(sc.StudentId)))[0].Status);

        using var h2 = new TestHarness();
        var sc2 = await h2.SeedScenarioAsync();
        var id2 = await Report(h2, sc2);
        await Suspend(h2, id2, Today, Today.AddDays(60));
        await Send(h2, new AppealIncidentCommand(sc2.StudentId, id2, "The exam rules allowed formula sheets."));
        await Send(h2, new DecideAppealCommand(Vp, id2, true, "Finding stands."));
        Assert.Contains("suspended", await TryRegister(h2, sc2));
        Assert.False((await Send(h2, new ListMyIncidentsQuery(sc2.StudentId)))[0].CanAppeal); // one appeal only
    }

    [Fact]
    public async Task Dismissed_CannotBeAppealed_AndAppealWindowCloses()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var id = await Report(h, sc);
        await Send(h, new DecideIncidentCommand(Dean, id, true, Sanction.None, "No evidence.", null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new AppealIncidentCommand(sc.StudentId, id, "Appeal of nothing here")));

        var id2 = await Report(h, sc);
        await Send(h, new DecideIncidentCommand(Dean, id2, false, Sanction.Warning, "Warned.", null, null));
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var i = await db.DisciplinaryIncidents.FirstAsync(x => x.Id == id2);
            db.Entry(i).Property(x => x.DecidedAtUtc).CurrentValue = DateTime.UtcNow.AddDays(-15);
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new AppealIncidentCommand(sc.StudentId, id2, "Appealing far too late")));
    }

    [Fact]
    public async Task Visibility_StudentsSeeOnlyTheirOwn_ReportersOnlyTheirReports_AndNoSelfReports()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Report(h, sc);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Send(h, new ReportIncidentCommand(sc.UserId, sc.StudentId, Today, IncidentCategory.Conduct, "Reporting myself for fun here.")));

        Assert.Single((await Send(h, new ListIncidentsQuery(Teacher, false, null))).Items);
        Assert.Empty((await Send(h, new ListIncidentsQuery(Guid.NewGuid(), false, null))).Items);
        var board = await Send(h, new ListIncidentsQuery(Dean, true, null));
        Assert.Single(board.Items);
        Assert.Equal("STU", board.Items[0].StudentIdNumber[..3]);
        Assert.Single(await Send(h, new SearchDisciplineStudentsQuery("STU")));
    }
}
