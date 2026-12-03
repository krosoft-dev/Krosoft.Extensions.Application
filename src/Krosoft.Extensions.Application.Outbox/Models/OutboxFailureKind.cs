namespace Krosoft.Extensions.Application.Outbox.Models;

/// <summary>
/// Nature d'un échec de traitement d'un message.
/// </summary>
public enum OutboxFailureKind
{
    /// <summary>
    /// Échec passager : le message est replanifié.
    /// </summary>
    Transient = 0,

    /// <summary>
    /// Échec définitif : le message passe en <see cref="OutboxMessageState.PermanentFailure" />.
    /// </summary>
    Permanent = 1
}
