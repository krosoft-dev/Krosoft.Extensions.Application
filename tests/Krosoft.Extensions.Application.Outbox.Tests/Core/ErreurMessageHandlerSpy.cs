using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

/// <summary>
/// Enregistre les appels reçus par <see cref="ErreurMessageHandler" /> et pilote l'exception qu'il lève.
/// </summary>
internal sealed class ErreurMessageHandlerSpy
{
    public Exception? ExceptionALever { get; set; }

    public Action<ErreurMessage>? PendantTraitement { get; set; }

    public List<(ErreurMessage Message, OutboxMessageContext Context)> Appels { get; } = [];
}
