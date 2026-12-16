using Krosoft.Extensions.Application.Outbox.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Krosoft.Extensions.Application.Outbox.Configurations;

/// <summary>
/// Configuration EF de la table <c>outbox_messages</c>.
/// </summary>
/// <param name="payloadColumnType">Type de colonne du payload (par exemple <c>jsonb</c> sous PostgreSQL), ou <c>null</c> pour le type par défaut du provider.</param>
public sealed class OutboxMessageConfiguration(string? payloadColumnType) : IEntityTypeConfiguration<OutboxMessage>
{
    internal const int LastErrorMaxLength = 4000;
    internal const int LockedByMaxLength = 200;
    internal const int OrderingKeyMaxLength = 200;
    internal const int StateMaxLength = 32;
    internal const int TypeMaxLength = 200;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(m => m.Type).HasColumnName("type").HasMaxLength(TypeMaxLength).IsRequired();

        var payload = builder.Property(m => m.Payload).HasColumnName("payload").IsRequired();
        if (!string.IsNullOrWhiteSpace(payloadColumnType))
        {
            payload.HasColumnType(payloadColumnType);
        }

        builder.Property(m => m.OrderingKey).HasColumnName("ordering_key").HasMaxLength(OrderingKeyMaxLength);
        builder.Property(m => m.State).HasColumnName("state").HasConversion<string>().HasMaxLength(StateMaxLength).IsRequired();
        builder.Property(m => m.AttemptCount).HasColumnName("attempt_count").IsRequired();
        builder.Property(m => m.NextAttemptAt).HasColumnName("next_attempt_at").IsRequired();
        builder.Property(m => m.LastError).HasColumnName("last_error").HasMaxLength(LastErrorMaxLength);
        builder.Property(m => m.LockedUntil).HasColumnName("locked_until");
        builder.Property(m => m.LockedBy).HasColumnName("locked_by").HasMaxLength(LockedByMaxLength);
        builder.Property(m => m.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(m => m.SentAt).HasColumnName("sent_at");

        builder.HasIndex(m => new { m.State, m.NextAttemptAt }).HasDatabaseName("ix_outbox_messages_state_next_attempt_at");
        builder.HasIndex(m => new { m.State, m.SentAt }).HasDatabaseName("ix_outbox_messages_state_sent_at");
        builder.HasIndex(m => new { m.State, m.CreatedAt }).HasDatabaseName("ix_outbox_messages_state_created_at");
        builder.HasIndex(m => new { m.OrderingKey, m.CreatedAt, m.Id })
               .HasDatabaseName("ix_outbox_messages_ordering_key_created_at_id");
    }
}
