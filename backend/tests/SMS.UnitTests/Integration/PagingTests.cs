using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common;
using SMS.Application.Features.Discipline;
using SMS.Domain.Entities.Students;

namespace SMS.UnitTests.Integration;

public class PagingTests
{
    [Fact]
    public void PageRequest_ClampsBadInput()
    {
        Assert.Equal(0, new PageRequest(0, 10).Skip);
        Assert.Equal(0, new PageRequest(-5, 10).Skip);
        Assert.Equal(200, new PageRequest(1, 100_000).SafeSize);
        Assert.Equal(1, new PageRequest(1, 0).SafeSize);
        Assert.Equal(20, new PageRequest(3, 10).Skip);
    }

    [Fact]
    public async Task Pages_DoNotOverlap_CoverEverything_AndReportTheTotal()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var reporter = Guid.NewGuid();
        for (int i = 0; i < 7; i++)
        {
            using var s = h.NewScope();
            await s.ServiceProvider.GetRequiredService<IMediator>().Send(new ReportIncidentCommand(reporter, sc.StudentId, DateOnly.FromDateTime(DateTime.UtcNow), IncidentCategory.Conduct, $"Incident number {i} with enough detail."));
        }

        async Task<Paged<IncidentDto>> Get(int page, int size)
        {
            using var s = h.NewScope();
            return await s.ServiceProvider.GetRequiredService<IMediator>().Send(new ListIncidentsQuery(reporter, true, null, new PageRequest(page, size)));
        }

        var p1 = await Get(1, 3); var p2 = await Get(2, 3); var p3 = await Get(3, 3); var p4 = await Get(4, 3);
        Assert.All(new[] { p1, p2, p3, p4 }, p => Assert.Equal(7, p.Total));
        Assert.Equal(new[] { 3, 3, 1, 0 }, new[] { p1.Items.Count, p2.Items.Count, p3.Items.Count, p4.Items.Count });
        var ids = p1.Items.Concat(p2.Items).Concat(p3.Items).Select(i => i.Id).ToList();
        Assert.Equal(7, ids.Distinct().Count());
    }
}
