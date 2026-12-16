using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

[TestClass]
public class OutboxOrderingKeySqliteTests : OutboxOrderingKeyTests<SqliteOutboxContext>
{
    private readonly SqliteTestDatabase _database = new();

    [TestCleanup]
    public void CleanupDatabase()
    {
        _database.Dispose();
    }

    protected override void AddDbContext(IServiceCollection services)
    {
        _database.AddDbContext(services);
    }

    protected override void InitializeDatabase(IServiceProvider serviceProvider)
    {
        SqliteTestDatabase.EnsureCreated(serviceProvider);
    }
}
