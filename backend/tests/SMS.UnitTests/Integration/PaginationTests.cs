using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.RegistrarPortal.Queries;

namespace SMS.UnitTests.Integration;

public class PaginationTests
{
    [Fact]
    public async Task StudentList_PagesAndCounts_AndStillMapsNames()
    {
        using var h = new TestHarness();
        await h.SeedScenarioAsync();
        using var s = h.NewScope();
        var m = s.ServiceProvider.GetRequiredService<IMediator>();

        Assert.Equal(1, await m.Send(new CountStudentsQuery()));
        Assert.Equal(1, await m.Send(new CountStudentsQuery("student@test")));
        Assert.Equal(0, await m.Send(new CountStudentsQuery("nobody")));

        var page1 = await m.Send(new GetAllStudentsQuery(Skip: 0, Take: 10));
        Assert.Equal("Test Student", Assert.Single(page1).FullName);
        Assert.Empty(await m.Send(new GetAllStudentsQuery(Skip: 10, Take: 10)));
    }
}
