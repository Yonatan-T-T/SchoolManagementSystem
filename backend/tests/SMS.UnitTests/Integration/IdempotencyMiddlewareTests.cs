extern alias api;

using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SMS.Infrastructure.Persistence;
using IdempotencyMiddleware = api::SMS.API.Middleware.IdempotencyMiddleware;

namespace SMS.UnitTests.Integration;

/// <summary>The reserve / replay / release cycle of the idempotency middleware, against a real database.</summary>
public class IdempotencyMiddlewareTests
{
    private const string Path = "/api/student/me/register";

    private sealed class Endpoint
    {
        public int Calls;
        public int Status = 200;
        public Task Handle(HttpContext ctx)
        {
            Calls++;
            ctx.Response.StatusCode = Status;
            return ctx.Response.WriteAsync($"{{\"call\":{Calls}}}");
        }
    }

    private static async Task<(int Status, string Body, bool Replayed)> Send(
        IdempotencyMiddleware middleware, IServiceProvider services, Guid userId, string key, string body)
    {
        var ctx = new DefaultHttpContext { RequestServices = services };
        ctx.Request.Method = "POST";
        ctx.Request.Path = Path;
        ctx.Request.Headers[IdempotencyMiddleware.IdempotencyHeaderName] = key;
        ctx.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "test"));
        var responseBody = new MemoryStream();
        ctx.Response.Body = responseBody;

        await middleware.InvokeAsync(ctx);

        return (ctx.Response.StatusCode, Encoding.UTF8.GetString(responseBody.ToArray()), ctx.Response.Headers.ContainsKey("X-Idempotent-Replay"));
    }

    private static (IdempotencyMiddleware, Endpoint) Build(TestHarness h)
    {
        var endpoint = new Endpoint();
        var middleware = new IdempotencyMiddleware(endpoint.Handle, h.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<IdempotencyMiddleware>.Instance);
        return (middleware, endpoint);
    }

    [Fact]
    public async Task SameUserSameKey_RunsOnce_AndReplaysTheFirstResult()
    {
        using var h = new TestHarness();
        var (mw, endpoint) = Build(h);
        var user = Guid.NewGuid();

        var first = await Send(mw, h.Services, user, "k1", "[\"a\"]");
        var second = await Send(mw, h.Services, user, "k1", "[\"a\"]");

        Assert.Equal(1, endpoint.Calls);
        Assert.Equal(200, second.Status);
        Assert.Equal(first.Body, second.Body);
        Assert.True(second.Replayed);
    }

    [Fact]
    public async Task AnotherUserWithTheSameKey_IsANewRequest_AndNeverSeesTheFirstUsersResponse()
    {
        using var h = new TestHarness();
        var (mw, endpoint) = Build(h);

        await Send(mw, h.Services, Guid.NewGuid(), "shared", "[\"a\"]");
        var other = await Send(mw, h.Services, Guid.NewGuid(), "shared", "[\"a\"]");

        Assert.Equal(2, endpoint.Calls);
        Assert.False(other.Replayed);
        Assert.Contains("\"call\":2", other.Body);
    }

    [Fact]
    public async Task SameKeyWithADifferentBody_IsAConflict()
    {
        using var h = new TestHarness();
        var (mw, endpoint) = Build(h);
        var user = Guid.NewGuid();

        await Send(mw, h.Services, user, "k2", "[\"a\"]");
        var conflict = await Send(mw, h.Services, user, "k2", "[\"b\"]");

        Assert.Equal(409, conflict.Status);
        Assert.Equal(1, endpoint.Calls);
    }

    [Fact]
    public async Task AFailedRequest_ReleasesItsKey_SoARetryRuns()
    {
        using var h = new TestHarness();
        var (mw, endpoint) = Build(h);
        var user = Guid.NewGuid();

        endpoint.Status = 500;
        await Send(mw, h.Services, user, "k3", "[\"a\"]");
        using (var scope = h.NewScope())
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<SMSDbContext>().IdempotencyRecords.CountAsync());

        endpoint.Status = 200;
        var retry = await Send(mw, h.Services, user, "k3", "[\"a\"]");
        Assert.Equal(200, retry.Status);
        Assert.False(retry.Replayed);
        Assert.Equal(2, endpoint.Calls);
    }

    [Fact]
    public async Task AMandatoryRouteWithoutAKey_IsRefusedBeforeRunning()
    {
        using var h = new TestHarness();
        var (mw, endpoint) = Build(h);
        var ctx = new DefaultHttpContext { RequestServices = h.Services };
        ctx.Request.Method = "POST";
        ctx.Request.Path = Path;
        ctx.Response.Body = new MemoryStream();

        await mw.InvokeAsync(ctx);

        Assert.Equal(400, ctx.Response.StatusCode);
        Assert.Equal(0, endpoint.Calls);
    }
}
