namespace Krosoft.Extensions.Application.Outbox.Interfaces;

/// <summary>
/// Enregistre des messages dans l'outbox.
/// </summary>
public interface IOutboxWriter
{
    /// <summary>
    /// Ajoute le message au <c>DbContext</c> du scope (celui de <c>IUnitOfWork</c>), sans sauvegarder : il est commité avec la transaction métier.
    /// </summary>
    /// <returns>Identifiant du message (clé d'idempotence).</returns>
    Guid Enqueue<TMessage>(TMessage message) where TMessage : notnull;

    /// <summary>
    /// Comme <see cref="Enqueue{TMessage}(TMessage)" />, avec une clé d'ordonnancement : les messages de même clé sont traités
    /// un par un, dans l'ordre d'enregistrement.
    /// </summary>
    /// <param name="message">Message à envoyer.</param>
    /// <param name="orderingKey">Clé d'ordonnancement (200 caractères maximum), par exemple l'identifiant du document concerné.</param>
    /// <returns>Identifiant du message (clé d'idempotence).</returns>
    Guid Enqueue<TMessage>(TMessage message, string orderingKey) where TMessage : notnull;

    /// <summary>
    /// Enregistre le message immédiatement dans son propre scope DI et son propre <c>DbContext</c>,
    /// indépendamment de l'état du contexte courant (cas d'usage : bloc <c>catch</c> d'un consumer).
    /// </summary>
    /// <returns>Identifiant du message (clé d'idempotence).</returns>
    Task<Guid> EnqueueIsolatedAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : notnull;

    /// <summary>
    /// Comme <see cref="EnqueueIsolatedAsync{TMessage}(TMessage, CancellationToken)" />, avec une clé d'ordonnancement :
    /// les messages de même clé sont traités un par un, dans l'ordre d'enregistrement.
    /// </summary>
    /// <param name="message">Message à envoyer.</param>
    /// <param name="orderingKey">Clé d'ordonnancement (200 caractères maximum), par exemple l'identifiant du document concerné.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Identifiant du message (clé d'idempotence).</returns>
    Task<Guid> EnqueueIsolatedAsync<TMessage>(TMessage message, string orderingKey, CancellationToken cancellationToken) where TMessage : notnull;
}
