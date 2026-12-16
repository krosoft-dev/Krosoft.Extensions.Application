using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

/// <summary>
/// Base SQLite en mémoire, partagée par tous les scopes via une connexion maintenue ouverte.
/// </summary>
internal sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public void AddDbContext(IServiceCollection services)
    {
        if (_connection.State != ConnectionState.Open)
        {
            _connection.Open();
        }

        services.AddDbContext<SqliteOutboxContext>(options => options.UseSqlite(_connection));
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<SqliteOutboxContext>());
    }

    public static void EnsureCreated(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        scope.ServiceProvider.GetRequiredService<SqliteOutboxContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
