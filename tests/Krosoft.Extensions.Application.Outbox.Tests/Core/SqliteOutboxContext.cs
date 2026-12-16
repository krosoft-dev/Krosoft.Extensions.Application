using Krosoft.Extensions.Application.Outbox.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

/// <summary>
/// Contexte SQLite : SQLite ne sait ni comparer ni trier des <see cref="DateTimeOffset" />, d'où la conversion en binaire.
/// </summary>
public sealed class SqliteOutboxContext(DbContextOptions<SqliteOutboxContext> options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyOutboxConfiguration();
    }
}
