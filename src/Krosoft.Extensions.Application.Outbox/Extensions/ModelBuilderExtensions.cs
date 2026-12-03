using Krosoft.Extensions.Application.Outbox.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Krosoft.Extensions.Application.Outbox.Extensions;

/// <summary>
/// Extensions de <see cref="ModelBuilder" /> pour l'outbox.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>
    /// Type de colonne recommandé pour le payload sous PostgreSQL.
    /// </summary>
    public const string PostgreSqlPayloadColumnType = "jsonb";

    /// <summary>
    /// Ajoute la table <c>outbox_messages</c> au modèle.
    /// </summary>
    /// <param name="modelBuilder">Modèle du contexte.</param>
    /// <param name="payloadColumnType">Type de colonne du payload : <see cref="PostgreSqlPayloadColumnType" /> sous PostgreSQL, <c>null</c> pour le type par défaut du provider.</param>
    public static ModelBuilder ApplyOutboxConfiguration(this ModelBuilder modelBuilder,
                                                        string? payloadColumnType = null) =>
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration(payloadColumnType));
}
