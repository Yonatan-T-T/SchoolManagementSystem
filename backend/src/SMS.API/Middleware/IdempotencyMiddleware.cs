using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities.Security;
using SMS.Infrastructure.Persistence;

namespace SMS.API.Middleware;

public class IdempotencyMiddleware
{
    private const string IdempotencyHeaderName = "X-Idempotency-Key";
    private readonly RequestDelegate _next;
    private readonly IServiceScopeFactory _scopeFactory;

    private static readonly HashSet<string> IdempotentRequiredRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/finance/payments",
        "/api/cashier/payments",
        "/api/finance/invoices/generate",
        "/api/finance/waivers/apply",
        "/api/student/courses/register",
        "/api/student/courses/drop"
    };

    public IdempotencyMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory)
    {
        _next = next;
        _scopeFactory = scopeFactory;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        string path = context.Request.Path.Value ?? string.Empty;
        string method = context.Request.Method;

        bool isMutation = HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method);
        if (!isMutation)
        {
            await _next(context);
            return;
        }

        bool isIdempotencyMandatory = IdempotentRequiredRoutes.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase));
        bool hasHeader = context.Request.Headers.TryGetValue(IdempotencyHeaderName, out var idempotencyKeyValues);

        if (!hasHeader)
        {
            if (isIdempotencyMandatory)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new
                {
                    type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
                    title = "Missing Idempotency Key",
                    status = StatusCodes.Status400BadRequest,
                    detail = $"The '{IdempotencyHeaderName}' header is strictly required for this critical financial/academic transaction to prevent duplicate execution."
                });
                return;
            }

            await _next(context);
            return;
        }

        string idempotencyKey = idempotencyKeyValues.ToString().Trim();
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new
            {
                title = "Invalid Idempotency Key",
                status = StatusCodes.Status400BadRequest,
                detail = "The idempotency key must be a valid non-empty string of at most 128 characters."
            });
            return;
        }

        // Enable request body buffering so it can be hashed and read multiple times
        context.Request.EnableBuffering();
        string requestBody;
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
        {
            requestBody = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
        }

        string requestHash = ComputeSha256(path + ":" + requestBody);

        using (var scope = _scopeFactory.CreateScope())
        {
            try
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<SMSDbContext>();

                var existingRecord = await dbContext.IdempotencyRecords
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Key == idempotencyKey);

                if (existingRecord != null)
                {
                    if (existingRecord.RequestHash != requestHash)
                    {
                        context.Response.StatusCode = StatusCodes.Status409Conflict;
                        context.Response.ContentType = "application/problem+json";
                        await context.Response.WriteAsJsonAsync(new
                        {
                            type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                            title = "Idempotency Conflict",
                            status = StatusCodes.Status409Conflict,
                            detail = "The idempotency key has already been used with a different request payload or target endpoint."
                        });
                        return;
                    }

                    // Return cached response
                    context.Response.StatusCode = existingRecord.ResponseStatusCode;
                    context.Response.ContentType = "application/json";
                    context.Response.Headers.Append("X-Cache-Lookup", "HIT-IDEMPOTENT");
                    await context.Response.WriteAsync(existingRecord.ResponseBody);
                    return;
                }
            }
            catch
            {
                // Database offline, proceed with execution
            }
        }

        // Capture downstream response
        var originalBodyStream = context.Response.Body;
        using var responseBodyMemoryStream = new MemoryStream();
        context.Response.Body = responseBodyMemoryStream;

        try
        {
            await _next(context);

            responseBodyMemoryStream.Position = 0;
            string responseBodyText = await new StreamReader(responseBodyMemoryStream).ReadToEndAsync();
            responseBodyMemoryStream.Position = 0;

            // Only cache successful or intentional responses
            if (context.Response.StatusCode >= 200 && context.Response.StatusCode < 300)
            {
                try
                {
                    using var saveScope = _scopeFactory.CreateScope();
                    var saveDbContext = saveScope.ServiceProvider.GetRequiredService<SMSDbContext>();

                    var record = new IdempotencyRecord(
                        idempotencyKey,
                        path,
                        requestHash,
                        context.Response.StatusCode,
                        responseBodyText,
                        TimeSpan.FromHours(24));

                    saveDbContext.IdempotencyRecords.Add(record);
                    await saveDbContext.SaveChangesAsync();
                }
                catch
                {
                    // Ignore DB save failure if offline
                }
            }

            await responseBodyMemoryStream.CopyToAsync(originalBodyStream);
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }
    }

    private static string ComputeSha256(string raw)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
