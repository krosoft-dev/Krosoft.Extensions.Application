using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Microsoft.EntityFrameworkCore;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Implémentation de <see cref="IOutboxAdmin" /> sur le contexte <typeparamref name="TContext" />.
/// </summary>
internal sealed class OutboxAdmin<TContext>(TContext context, TimeProvider timeProvider) : IOutboxAdmin
    where TContext : DbContext
{
    public async Task<bool> RequeueAsync(Guid id, CancellationToken cancellationToken)
    {
        var message = await FindPermanentFailureAsync(id, cancellationToken);
        if (message is null)
        {
            return false;
        }

        message.State = OutboxMessageState.Pending;
        message.AttemptCount = 0;
        message.NextAttemptAt = timeProvider.GetUtcNow();
        message.LockedUntil = null;
        message.LockedBy = null;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var message = await FindPermanentFailureAsync(id, cancellationToken);
        if (message is null)
        {
            return false;
        }

        context.Set<OutboxMessage>().Remove(message);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    public Task<int> CountBlockedAsync(CancellationToken cancellationToken)
    {
        var messages = context.Set<OutboxMessage>();
        return messages.CountAsync(m => m.State == OutboxMessageState.Pending
                                        && m.OrderingKey != null
                                        && messages.Any(p => p.OrderingKey == m.OrderingKey
                                                             && p.State == OutboxMessageState.PermanentFailure
                                                             && (p.CreatedAt < m.CreatedAt
                                                                 || (p.CreatedAt == m.CreatedAt && p.Id.CompareTo(m.Id) < 0))),
                                   cancellationToken);
    }

    private Task<OutboxMessage?> FindPermanentFailureAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<OutboxMessage>()
               .AsTracking()
               .FirstOrDefaultAsync(m => m.Id == id && m.State == OutboxMessageState.PermanentFailure, cancellationToken);
}
