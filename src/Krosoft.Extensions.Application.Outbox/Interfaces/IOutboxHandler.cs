using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Interfaces;

/// <summary>
/// Traite les messages d'un type donné. Le traitement doit être idempotent sur <see cref="OutboxMessageContext.Id" /> :
/// un message peut être livré plusieurs fois (bail expiré, arrêt brutal).
/// </summary>
/// <typeparam name="TMessage">Type du message.</typeparam>
public interface IOutboxHandler<in TMessage>
{
    /// <summary>
    /// Traite le message. Une exception déclenche une nouvelle tentative ou un échec définitif selon <see cref="IOutboxFailureClassifier" />.
    /// </summary>
    Task HandleAsync(TMessage message, OutboxMessageContext context, CancellationToken cancellationToken);
}
