using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMS.Application.Features.Waitlist;

namespace SMS.Infrastructure.Services;

/// <summary>Expires unclaimed seat offers and passes the seat to the next student in line.</summary>
public class WaitlistExpiryWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WaitlistExpiryWorker> _logger;

    public WaitlistExpiryWorker(IServiceScopeFactory scopeFactory, ILogger<WaitlistExpiryWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                int offered = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new ProcessWaitlistsCommand(), stoppingToken);
                if (offered > 0) _logger.LogInformation("Waitlist sweep offered {Count} seat(s).", offered);
            }
            catch (SMS.Application.Common.Exceptions.FeatureUnavailableException)
            {
                // K-12 schools have no waitlists: nothing to sweep, and nothing worth logging every ten minutes.
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Waitlist sweep failed.");
            }
            try { await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }
}
