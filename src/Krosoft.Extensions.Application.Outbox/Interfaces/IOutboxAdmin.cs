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

    /// <summary>
    /// Supprime un message en échec définitif, ce qui débloque les messages suivants de sa clé d'ordonnancement.
    /// </summary>
    /// <returns><c>true</c> si le message a été supprimé, <c>false</c> s'il n'existe pas ou n'est pas en échec définitif.</returns>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Compte les messages en attente bloqués derrière un message antérieur de même clé d'ordonnancement en échec définitif.
    /// Ils ne seront traités qu'après la relance (<see cref="RequeueAsync" />) ou la suppression (<see cref="DeleteAsync" />) de ce message.
    /// </summary>
    Task<int> CountBlockedAsync(CancellationToken cancellationToken);
}
