using System.Text.Json;
using Krosoft.Extensions.Application.Outbox.Configurations;
using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Core.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Implémentation de <see cref="IOutboxWriter" /> : <see cref="Enqueue{TMessage}(TMessage)" /> écrit dans le <typeparamref name="TContext" /> du scope,
/// la même instance que celle de <c>IUnitOfWork</c> et des repositories Krosoft.
/// </summary>
internal sealed class OutboxWriter<TContext>(TContext context,
                                             IServiceScopeFactory serviceScopeFactory,
                                             OutboxTypeRegistry registry,
                                             OutboxOptions options,
                                             TimeProvider timeProvider) : IOutboxWriter
    where TContext : DbContext
{
    public Guid Enqueue<TMessage>(TMessage message) where TMessage : notnull =>
        Add(Create(message, null));

    public Guid Enqueue<TMessage>(TMessage message, string orderingKey) where TMessage : notnull =>
        Add(Create(message, ValidateOrderingKey(orderingKey)));

    public Task<Guid> EnqueueIsolatedAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : notnull =>
        AddIsolatedAsync(Create(message, null), cancellationToken);

    public Task<Guid> EnqueueIsolatedAsync<TMessage>(TMessage message, string orderingKey, CancellationToken cancellationToken) where TMessage : notnull =>
        AddIsolatedAsync(Create(message, ValidateOrderingKey(orderingKey)), cancellationToken);

    private Guid Add(OutboxMessage entity)
    {
        context.Set<OutboxMessage>().Add(entity);
        return entity.Id;
    }

    private async Task<Guid> AddIsolatedAsync(OutboxMessage entity, CancellationToken cancellationToken)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var isolatedContext = scope.ServiceProvider.GetRequiredService<TContext>();
        isolatedContext.Set<OutboxMessage>().Add(entity);
        await isolatedContext.SaveChangesAsync(cancellationToken);

        return entity.Id;
    }

    private static string ValidateOrderingKey(string orderingKey)
    {
        Guard.IsNotNullOrWhiteSpace(nameof(orderingKey), orderingKey);
        Guard.HasMaxLength(nameof(orderingKey), orderingKey, OutboxMessageConfiguration.OrderingKeyMaxLength);
        return orderingKey;
    }

    private OutboxMessage Create<TMessage>(TMessage message, string? orderingKey) where TMessage : notnull
    {
        var now = timeProvider.GetUtcNow();

        return new OutboxMessage
        {
            Id = Guid.CreateVersion7(now),
            Type = registry.GetKey(typeof(TMessage)),
            Payload = JsonSerializer.Serialize(message, options.JsonSerializerOptions),
            OrderingKey = orderingKey,
            State = OutboxMessageState.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now
        };
    }
}
