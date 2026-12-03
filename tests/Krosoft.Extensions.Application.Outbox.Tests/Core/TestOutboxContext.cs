using Krosoft.Extensions.Application.Outbox.Extensions;
using Microsoft.EntityFrameworkCore;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

internal sealed class TestOutboxContext(DbContextOptions<TestOutboxContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyOutboxConfiguration();
    }
}
