using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Extensions;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Data.EntityFramework.Extensions;
using Krosoft.Extensions.Data.EntityFramework.InMemory.Extensions;
using Krosoft.Extensions.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

/// <summary>
/// Monte une outbox sur un contexte InMemory, avec une horloge contrôlée et un handler espion pour <see cref="ErreurMessage" />.
/// </summary>
public abstract class OutboxBaseTest : BaseTest
{
    internal const string InstanceId = "instance-test";

    internal FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero));

    internal ErreurMessageHandlerSpy Spy { get; } = new();

    internal ServiceProvider ServiceProvider { get; private set; } = null!;

    [TestInitialize]
    public void InitializeOutbox()
    {
        ServiceProvider = CreateOutboxProvider();
    }

    [TestCleanup]
    public void CleanupOutbox()
    {
        ServiceProvider.Dispose();
    }

    internal void ConfigureOutbox(Action<OutboxOptions> configure)
    {
        ServiceProvider.Dispose();
        ServiceProvider = CreateOutboxProvider(configure);
    }

    private ServiceProvider CreateOutboxProvider(Action<OutboxOptions>? configure = null) =>
        CreateServiceCollection(services =>
        {
            services.AddLogging();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton(Spy);
            services.AddDbContextInMemory<TestOutboxContext>(true);
            services.AddRepositories();
            services.AddOutbox<TestOutboxContext>(options =>
                    {
                        options.InstanceId = InstanceId;
                        configure?.Invoke(options);
                    })
                    .AddOutboxHandler<ErreurMessage, ErreurMessageHandler>("connecteur.erreur");
        });

    internal async Task<List<OutboxMessage>> GetMessagesAsync()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestOutboxContext>();
        return await context.Set<OutboxMessage>().ToListAsync();
    }

    internal async Task<OutboxMessage> GetMessageAsync(Guid id)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestOutboxContext>();
        return await context.Set<OutboxMessage>().SingleAsync(m => m.Id == id);
    }

    internal async Task AddMessagesAsync(params OutboxMessage[] messages)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestOutboxContext>();
        context.Set<OutboxMessage>().AddRange(messages);
        await context.SaveChangesAsync();
    }
}
