using Krosoft.Extensions.Application.Outbox.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Draine l'outbox toutes les <see cref="OutboxOptions.PollingInterval" /> et purge les messages envoyés
/// toutes les <see cref="OutboxOptions.PurgeInterval" />.
/// </summary>
internal sealed class OutboxDrainerHostedService<TContext>(OutboxProcessor<TContext> processor,
                                                           OutboxOptions options,
                                                           TimeProvider timeProvider,
                                                           ILogger<OutboxDrainerHostedService<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private DateTimeOffset _nextPurgeAt = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.PollingInterval, timeProvider);
        do
        {
            await RunOnceAsync(stoppingToken);
        } while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            int leased;
            do
            {
                leased = await processor.DrainAsync(cancellationToken);
            } while (leased >= options.BatchSize && !cancellationToken.IsCancellationRequested);

            var now = timeProvider.GetUtcNow();
            if (now >= _nextPurgeAt)
            {
                _nextPurgeAt = now + options.PurgeInterval;
                var purged = await processor.PurgeAsync(cancellationToken);
                logger.LogDebug("Outbox : {Count} message(s) envoyé(s) purgé(s).", purged);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Arrêt de l'hôte.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Outbox : erreur lors du drain.");
        }
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
