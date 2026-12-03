namespace Krosoft.Extensions.Application.Outbox.Interfaces;

/// <summary>
/// Opérations d'administration de l'outbox.
/// </summary>
public interface IOutboxAdmin
{
    /// <summary>
    /// Remet un message en échec définitif en attente : compteur de tentatives à zéro, prochaine tentative immédiate.
    /// </summary>
    /// <returns><c>true</c> si le message a été remis en attente, <c>false</c> s'il n'existe pas ou n'est pas en échec définitif.</returns>
    Task<bool> RequeueAsync(Guid id, CancellationToken cancellationToken);
}
