using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities.Security;
using SMS.Infrastructure.Persistence;

namespace SMS.API.Middleware;

/// <summary>
/// Makes retried or double-submitted mutations safe. Runs after authentication, so:
/// <list type="bullet">
/// <item>keys are scoped to the signed-in user (another user's key never matches, and no cached response is served to them);</item>
/// <item>a key is reserved before the request runs, so a concurrent duplicate gets 409 instead of executing twice;</item>
/// <item>only successful responses are kept (24 h); a failed request releases its key so it can be retried.</item>
/// </list>
/// </summary>
public class IdempotencyMiddleware
{
    public const string IdempotencyHeaderName = "X-Idempotency-Key";
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    private readonly RequestDelegate _next;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IdempotencyMiddleware> _logger;

    public IdempotencyMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory, ILogger<IdempotencyMiddleware> logger)
    {
        _next = next;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        string path = context.Request.Path.Value ?? string.Empty;
        string method = context.Request.Method;

        bool isMutation = HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
        if (!isMutation || SMS.Application.Common.Security.IdempotencyPolicy.IsNeverStored(path))
        {
            await _next(context);
            return;
        }

        bool hasHeader = context.Request.Headers.TryGetValue(IdempotencyHeaderName, out var idempotencyKeyValues);
        if (!hasHeader)
        {
            if (SMS.Application.Common.Security.IdempotencyPolicy.IsKeyRequired(path))
            {
                await WriteProblem(context, StatusCodes.Status400BadRequest, "Missing Idempotency Key",
                    $"The '{IdempotencyHeaderName}' header is required for this transaction to prevent duplicate execution.");
                return;
            }

            await _next(context);
            return;
        }

        string clientKey = idempotencyKeyValues.ToString().Trim();
        if (string.IsNullOrWhiteSpace(clientKey) || clientKey.Length > 128)
        {
            await WriteProblem(context, StatusCodes.Status400BadRequest, "Invalid Idempotency Key",
                "The idempotency key must be a non-empty string of at most 128 characters.");
            return;
        }

        // Scope the key to the caller: the same client key from two users is two different records.
        string caller = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub") ?? "anonymous";
        string storedKey = Sha256Hex(caller + ":" + clientKey);

        context.Request.EnableBuffering();
        string requestBody;
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
        {
            requestBody = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
        }
        string requestHash = Sha256Hex(method + " " + path + ":" + requestBody);

        // 1) Replay, refuse, or reserve.
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var now = DateTime.UtcNow;
            var existing = await db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Key == storedKey);

            if (existing != null && existing.IsExpired(now))
            {
                db.IdempotencyRecords.Remove(existing);
                await db.SaveChangesAsync();
                existing = null;
            }

            if (existing != null)
            {
                if (existing.RequestHash != requestHash)
                {
                    await WriteProblem(context, StatusCodes.Status409Conflict, "Idempotency Conflict",
                        "This idempotency key was already used with a different request.");
                    return;
                }

                if (existing.IsPending)
                {
                    await WriteProblem(context, StatusCodes.Status409Conflict, "Request In Progress",
                        "The same request is still being processed. Wait a moment and refresh.");
                    return;
                }

                context.Response.StatusCode = existing.ResponseStatusCode;
                context.Response.ContentType = "application/json";
                context.Response.Headers.Append("X-Idempotent-Replay", "true");
                await context.Response.WriteAsync(existing.ResponseBody);
                return;
            }

            db.IdempotencyRecords.Add(IdempotencyRecord.Pending(storedKey, path, requestHash, Lifetime));
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Unique index on Key: a concurrent duplicate reserved it first.
                await WriteProblem(context, StatusCodes.Status409Conflict, "Request In Progress",
                    "The same request is already being processed. Wait a moment and refresh.");
                return;
            }
        }

        // 2) Run the request, capturing the response.
        var originalBodyStream = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        bool succeeded = false;

        try
        {
            await _next(context);

            buffer.Position = 0;
            string responseBodyText = await new StreamReader(buffer).ReadToEndAsync();
            buffer.Position = 0;

            succeeded = context.Response.StatusCode is >= 200 and < 300;
            if (succeeded)
            {
                try
                {
                    await CompleteAsync(storedKey, context.Response.StatusCode, responseBodyText);
                }
                catch (Exception ex)
                {
                    // The action itself succeeded, so the caller must see its real result. The reservation stays
                    // pending: a retry with this key gets "in progress" instead of running the payment again.
                    _logger.LogError(ex, "Could not store the idempotent response for {Path}; the key stays reserved.", path);
                }
            }

            await buffer.CopyToAsync(originalBodyStream);
        }
        finally
        {
            context.Response.Body = originalBodyStream;
            // Failed or threw: release the reservation so the user can retry with the same key.
            if (!succeeded)
                await ReleaseAsync(storedKey);
        }
    }

    private async Task CompleteAsync(string storedKey, int status, string body)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var record = await db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Key == storedKey);
        if (record == null) return;
        record.Complete(status, body);
        await db.SaveChangesAsync();
    }

    private async Task ReleaseAsync(string storedKey)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var record = await db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Key == storedKey);
            if (record is { IsPending: true })
            {
                db.IdempotencyRecords.Remove(record);
                await db.SaveChangesAsync();
            }
        }
        catch
        {
            // The reservation expires on its own after 24 h; never mask the request's real error.
        }
    }

    private static Task WriteProblem(HttpContext context, int status, string title, string detail)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        return context.Response.WriteAsJsonAsync(new { title, status, detail });
    }

    private static string Sha256Hex(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
}
