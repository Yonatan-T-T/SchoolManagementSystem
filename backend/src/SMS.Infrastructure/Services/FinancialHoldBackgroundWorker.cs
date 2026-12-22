using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMS.Application.Features.FinancePortal.Commands;

namespace SMS.Infrastructure.Services;

public class FinancialHoldBackgroundWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<FinancialHoldBackgroundWorker> _logger;
    private readonly TimeSpan _checkInterval;

    public FinancialHoldBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<FinancialHoldBackgroundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        // Check interval: can run hourly or daily; for production background service we use 1 hour
        _checkInterval = TimeSpan.FromHours(1);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("FinancialHoldBackgroundWorker started. Periodic evaluation interval: {Interval}.", _checkInterval);

        // Initial delay before first evaluation run
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EvaluateFinancialHoldsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "An error occurred while evaluating automated financial holds in background worker.");
            }

            try
            {
                await Task.Delay(_checkInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("FinancialHoldBackgroundWorker is stopping.");
    }

    public async Task<int> EvaluateFinancialHoldsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Persistence.SMSDbContext>();

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            bool canConnect = await dbContext.Database.CanConnectAsync(cts.Token);
            if (!canConnect)
            {
                return 0;
            }
        }
        catch
        {
            return 0;
        }

        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        _logger.LogInformation("Evaluating automated financial holds across student ledger balances...");
        int holdsPlaced = await mediator.Send(new EvaluateFinancialHoldsCommand(100.00m, SMS.Domain.ValueObjects.Money.DefaultCurrency), cancellationToken);
        _logger.LogInformation("Financial hold evaluation complete. Newly placed active holds: {Count}.", holdsPlaced);
        return holdsPlaced;
    }
}
