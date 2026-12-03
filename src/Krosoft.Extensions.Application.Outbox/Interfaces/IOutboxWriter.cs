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
    /// Enregistre le message immédiatement dans son propre scope DI et son propre <c>DbContext</c>,
    /// indépendamment de l'état du contexte courant (cas d'usage : bloc <c>catch</c> d'un consumer).
    /// </summary>
    /// <returns>Identifiant du message (clé d'idempotence).</returns>
    Task<Guid> EnqueueIsolatedAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : notnull;
}
