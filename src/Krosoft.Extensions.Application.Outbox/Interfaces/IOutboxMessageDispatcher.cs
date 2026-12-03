using System.Text.Json;
using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Interfaces;

/// <summary>
/// Désérialise un payload et l'aiguille vers le handler typé enregistré pour sa clé.
/// </summary>
internal interface IOutboxMessageDispatcher
{
    /// <summary>
    /// Clé stable du type de message.
    /// </summary>
    string Type { get; }

    /// <summary>
    /// Type CLR du message.
    /// </summary>
    Type MessageType { get; }

    /// <summary>
    /// Désérialise le payload puis appelle le handler résolu dans <paramref name="serviceProvider" />.
    /// </summary>
    Task DispatchAsync(IServiceProvider serviceProvider,
                       string payload,
                       OutboxMessageContext context,
                       JsonSerializerOptions jsonSerializerOptions,
                       CancellationToken cancellationToken);
}
