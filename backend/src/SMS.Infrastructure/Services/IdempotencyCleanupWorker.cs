using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Services;

/// <summary>Deletes idempotency records past their 24-hour lifetime so the table does not grow forever.</summary>
public class IdempotencyCleanupWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IdempotencyCleanupWorker> _logger;

    public IdempotencyCleanupWorker(IServiceScopeFactory scopeFactory, ILogger<IdempotencyCleanupWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); } catch (OperationCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int removed = await PurgeExpiredAsync(_scopeFactory, DateTime.UtcNow, stoppingToken);
                if (removed > 0) _logger.LogInformation("Removed {Count} expired idempotency record(s).", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Idempotency cleanup failed.");
            }
            try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }

    public static async Task<int> PurgeExpiredAsync(IServiceScopeFactory scopeFactory, DateTime utcNow, CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        return await db.IdempotencyRecords.Where(r => r.ExpiresAtUtc <= utcNow).ExecuteDeleteAsync(ct);
    }
}
