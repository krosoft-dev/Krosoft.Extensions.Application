namespace Krosoft.Extensions.Application.Outbox.Models;

/// <summary>
/// Contexte de traitement d'un message, transmis au handler.
/// </summary>
/// <param name="Id">Identifiant du message, à utiliser comme clé d'idempotence auprès du destinataire.</param>
/// <param name="Type">Clé du type de message.</param>
/// <param name="Attempt">Numéro de la tentative en cours (1 pour la première).</param>
/// <param name="CreatedAt">Date d'enregistrement du message.</param>
public sealed record OutboxMessageContext(Guid Id,
                                          string Type,
                                          int Attempt,
                                          DateTimeOffset CreatedAt)
{
    /// <summary>
    /// Clé d'ordonnancement du message, <c>null</c> s'il n'en a pas.
    /// </summary>
    public string? OrderingKey { get; init; }
}
