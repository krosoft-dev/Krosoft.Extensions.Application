namespace Krosoft.Extensions.Application.Outbox.Models;

/// <summary>
/// État d'un message de l'outbox.
/// </summary>
public enum OutboxMessageState
{
    /// <summary>
    /// En attente de traitement (premier envoi ou nouvelle tentative planifiée).
    /// </summary>
    Pending = 0,

    /// <summary>
    /// Traité avec succès.
    /// </summary>
    Sent = 1,

    /// <summary>
    /// En échec définitif : n'est plus retenté automatiquement, ni purgé.
    /// </summary>
    PermanentFailure = 2
}
