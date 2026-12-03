using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

internal sealed class StatutMessageHandler : IOutboxHandler<StatutMessage>
{
    public Task HandleAsync(StatutMessage message, OutboxMessageContext context, CancellationToken cancellationToken) => Task.CompletedTask;
}
