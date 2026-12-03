using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

internal sealed class ErreurMessageHandler(ErreurMessageHandlerSpy spy) : IOutboxHandler<ErreurMessage>
{
    public Task HandleAsync(ErreurMessage message, OutboxMessageContext context, CancellationToken cancellationToken)
    {
        spy.Appels.Add((message, context));
        spy.PendantTraitement?.Invoke(message);
        return spy.ExceptionALever is null
            ? Task.CompletedTask
            : Task.FromException(spy.ExceptionALever);
    }
}
