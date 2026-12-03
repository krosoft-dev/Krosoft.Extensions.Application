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
        var message = await context.Set<OutboxMessage>()
                                   .AsTracking()
                                   .FirstOrDefaultAsync(m => m.Id == id && m.State == OutboxMessageState.PermanentFailure, cancellationToken);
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
}
