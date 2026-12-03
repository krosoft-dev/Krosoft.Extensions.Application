using System.Text.Json;
using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Implémentation de <see cref="IOutboxWriter" /> : <see cref="Enqueue{TMessage}" /> écrit dans le <see cref="DbContext" /> du scope
/// (celui de <c>IUnitOfWork</c> et des repositories Krosoft), à défaut dans <typeparamref name="TContext" />.
/// </summary>
internal sealed class OutboxWriter<TContext>(IServiceProvider serviceProvider,
                                             IServiceScopeFactory serviceScopeFactory,
                                             OutboxTypeRegistry registry,
                                             OutboxOptions options,
                                             TimeProvider timeProvider) : IOutboxWriter
    where TContext : DbContext
{
    public Guid Enqueue<TMessage>(TMessage message) where TMessage : notnull
    {
        var context = serviceProvider.GetService<DbContext>() ?? serviceProvider.GetRequiredService<TContext>();
        var entity = Create(message);
        context.Set<OutboxMessage>().Add(entity);
        return entity.Id;
    }

    public async Task<Guid> EnqueueIsolatedAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : notnull
    {
        var entity = Create(message);

        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var isolatedContext = scope.ServiceProvider.GetRequiredService<TContext>();
        isolatedContext.Set<OutboxMessage>().Add(entity);
        await isolatedContext.SaveChangesAsync(cancellationToken);

        return entity.Id;
    }

    private OutboxMessage Create<TMessage>(TMessage message) where TMessage : notnull
    {
        var now = timeProvider.GetUtcNow();

        return new OutboxMessage
        {
            Id = Guid.CreateVersion7(now),
            Type = registry.GetKey(typeof(TMessage)),
            Payload = JsonSerializer.Serialize(message, options.JsonSerializerOptions),
            State = OutboxMessageState.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now
        };
    }
}
