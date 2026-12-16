using Krosoft.Extensions.Application.Outbox.Configurations;
using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Data.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Bail, traitement et purge des messages de l'outbox stockés dans <typeparamref name="TContext" />.
/// </summary>
internal sealed class OutboxProcessor<TContext>(IServiceScopeFactory serviceScopeFactory,
                                                OutboxTypeRegistry registry,
                                                IOutboxFailureClassifier failureClassifier,
                                                OutboxOptions options,
                                                TimeProvider timeProvider,
                                                ILogger<OutboxProcessor<TContext>> logger)
    where TContext : DbContext
{
    /// <summary>
    /// Prend un lot en bail puis traite chaque message dans son propre scope. Le lot est abandonné dès que le bail expire,
    /// les messages restants pouvant déjà être repris par une autre instance.
    /// </summary>
    /// <returns>Nombre de messages pris en bail.</returns>
    public async Task<int> DrainAsync(CancellationToken cancellationToken)
    {
        var messages = await LeaseAsync(cancellationToken);
        for (var i = 0; i < messages.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var message = messages[i];
            if (timeProvider.GetUtcNow() >= message.LockedUntil)
            {
                logger.LogInformation("Outbox : bail expiré, {Count} message(s) du lot non traité(s) à partir du message {MessageId}.",
                                      messages.Count - i, message.Id);
                break;
            }

            await ProcessAsync(message, cancellationToken);
        }

        return messages.Count;
    }

    /// <summary>
    /// Supprime les messages envoyés plus anciens que <see cref="OutboxOptions.SentRetention" />.
    /// </summary>
    /// <returns>Nombre de messages supprimés.</returns>
    public async Task<int> PurgeAsync(CancellationToken cancellationToken)
    {
        var threshold = timeProvider.GetUtcNow() - options.SentRetention;

        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var query = context.Set<OutboxMessage>().Where(m => m.State == OutboxMessageState.Sent && m.SentAt < threshold);

        if (context.Database.IsRelational())
        {
            return await query.ExecuteDeleteAsync(cancellationToken);
        }

        // Les providers non relationnels (InMemory) ne gèrent pas ExecuteDelete.
        var messages = await query.AsTracking().ToListAsync(cancellationToken);
        context.Set<OutboxMessage>().RemoveRange(messages);
        await context.SaveChangesAsync(cancellationToken);
        return messages.Count;
    }

    internal async Task<IReadOnlyList<OutboxMessage>> LeaseAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();

        // Le verrou FOR UPDATE SKIP LOCKED n'a d'effet que dans une transaction explicite ; InMemory n'en gère pas.
        await using var transaction = context.Database.IsRelational()
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var all = context.Set<OutboxMessage>();
        var messages = await all.AsTracking()
                                .Where(m => m.State == OutboxMessageState.Pending
                                            && m.NextAttemptAt <= now
                                            && (m.LockedUntil == null || m.LockedUntil <= now)
                                            && (m.OrderingKey == null
                                                || !all.Any(p => p.OrderingKey == m.OrderingKey
                                                                 && p.State != OutboxMessageState.Sent
                                                                 && (p.CreatedAt < m.CreatedAt
                                                                     || (p.CreatedAt == m.CreatedAt && p.Id.CompareTo(m.Id) < 0)))))
                                .OrderBy(m => m.NextAttemptAt)
                                .Take(options.BatchSize)
                                .ForUpdateSkipLocked()
                                .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            message.LockedUntil = now + options.LeaseDuration;
            message.LockedBy = options.InstanceId;
        }

        await context.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return messages;
    }

    internal async Task ProcessAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var context = new OutboxMessageContext(message.Id, message.Type, message.AttemptCount + 1, message.CreatedAt)
        {
            OrderingKey = message.OrderingKey
        };

        var dispatcher = registry.Find(message.Type);
        if (dispatcher is null)
        {
            var error = $"Aucun handler enregistré pour le type de message '{message.Type}'.";
            logger.LogError("Outbox : message {MessageId} de type {MessageType} en échec définitif : {Error}", message.Id, message.Type, error);
            await CompleteAsync(message.Id, m => MarkPermanentFailure(m, error));
            return;
        }

        try
        {
            await using (var scope = serviceScopeFactory.CreateAsyncScope())
            {
                await dispatcher.DispatchAsync(scope.ServiceProvider, message.Payload, context, options.JsonSerializerOptions, cancellationToken);
            }

            await CompleteAsync(message.Id, MarkSent);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await HandleFailureAsync(message, context.Attempt, ex);
        }
    }

    private async Task HandleFailureAsync(OutboxMessage message, int attempt, Exception exception)
    {
        var error = $"{exception.GetType().Name} : {exception.Message}";
        var kind = failureClassifier.Classify(exception);

        if (kind == OutboxFailureKind.Permanent || attempt >= options.MaxAttempts)
        {
            logger.LogError(exception,
                            "Outbox : message {MessageId} de type {MessageType} en échec définitif après {Attempt} tentative(s) ({FailureKind}).",
                            message.Id, message.Type, attempt, kind);
            await CompleteAsync(message.Id, m =>
            {
                m.AttemptCount = attempt;
                MarkPermanentFailure(m, error);
            });
            return;
        }

        var nextAttemptAt = timeProvider.GetUtcNow() + GetRetryDelay(attempt);
        logger.LogWarning(exception,
                          "Outbox : échec passager du message {MessageId} de type {MessageType} (tentative {Attempt}), nouvelle tentative à {NextAttemptAt}.",
                          message.Id, message.Type, attempt, nextAttemptAt);
        await CompleteAsync(message.Id, m =>
        {
            m.AttemptCount = attempt;
            m.LastError = Truncate(error);
            m.NextAttemptAt = nextAttemptAt;
        });
    }

    internal TimeSpan GetRetryDelay(int attempt)
    {
        var factor = Math.Pow(2, Math.Max(0, attempt - 1));
        var delay = options.MinRetryDelay.TotalMilliseconds * factor;
        return delay >= options.MaxRetryDelay.TotalMilliseconds
            ? options.MaxRetryDelay
            : TimeSpan.FromMilliseconds(delay);
    }

    private void MarkSent(OutboxMessage message)
    {
        message.State = OutboxMessageState.Sent;
        message.SentAt = timeProvider.GetUtcNow();
        message.LastError = null;
    }

    private static void MarkPermanentFailure(OutboxMessage message, string error)
    {
        message.State = OutboxMessageState.PermanentFailure;
        message.LastError = Truncate(error);
    }

    /// <summary>
    /// Applique la mise à jour dans un scope neuf, pour ne pas sauvegarder les modifications laissées par le handler,
    /// et seulement si l'instance détient toujours le bail.
    /// </summary>
    private async Task CompleteAsync(Guid id, Action<OutboxMessage> apply)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();

        var message = await context.Set<OutboxMessage>()
                                   .AsTracking()
                                   .FirstOrDefaultAsync(m => m.Id == id
                                                             && m.State == OutboxMessageState.Pending
                                                             && m.LockedBy == options.InstanceId,
                                                        CancellationToken.None);
        if (message is null)
        {
            logger.LogWarning("Outbox : bail perdu sur le message {MessageId}, mise à jour ignorée.", id);
            return;
        }

        apply(message);
        message.LockedUntil = null;
        message.LockedBy = null;
        await context.SaveChangesAsync(CancellationToken.None);
    }

    private static string Truncate(string value) =>
        value.Length <= OutboxMessageConfiguration.LastErrorMaxLength
            ? value
            : value[..OutboxMessageConfiguration.LastErrorMaxLength];
}
