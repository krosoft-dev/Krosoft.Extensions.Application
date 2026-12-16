using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Entities;

/// <summary>
/// Message en attente d'envoi, stocké dans la table <c>outbox_messages</c>.
/// </summary>
public class OutboxMessage
{
    /// <summary>
    /// Identifiant (Guid v7), transmis au handler comme clé d'idempotence.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Clé stable du type de message, déclarée à l'enregistrement du handler.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Message sérialisé en JSON.
    /// </summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>
    /// Clé d'ordonnancement : les messages de même clé sont traités un par un, dans l'ordre <c>(CreatedAt, Id)</c>.
    /// <c>null</c> : aucun ordre garanti.
    /// </summary>
    public string? OrderingKey { get; set; }

    /// <summary>
    /// État du message.
    /// </summary>
    public OutboxMessageState State { get; set; }

    /// <summary>
    /// Nombre de tentatives en échec.
    /// </summary>
    public int AttemptCount { get; set; }

    /// <summary>
    /// Date à partir de laquelle le message peut être traité.
    /// </summary>
    public DateTimeOffset NextAttemptAt { get; set; }

    /// <summary>
    /// Dernière erreur rencontrée.
    /// </summary>
    public string? LastError { get; set; }

    /// <summary>
    /// Fin du bail posé par l'instance qui traite le message.
    /// </summary>
    public DateTimeOffset? LockedUntil { get; set; }

    /// <summary>
    /// Identifiant de l'instance qui détient le bail.
    /// </summary>
    public string? LockedBy { get; set; }

    /// <summary>
    /// Date d'enregistrement.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Date d'envoi effectif.
    /// </summary>
    public DateTimeOffset? SentAt { get; set; }
}
