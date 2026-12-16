using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Extensions;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Data.EntityFramework.Extensions;
using Krosoft.Extensions.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

/// <summary>
/// Monte une outbox sur <typeparamref name="TContext" />, dont le provider est fourni par la classe dérivée,
/// avec une horloge contrôlée et un handler espion pour <see cref="ErreurMessage" />.
/// </summary>
public abstract class OutboxProviderBaseTest<TContext> : BaseTest
    where TContext : DbContext
{
    internal const string InstanceId = "instance-test";

    internal FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero));

    internal ErreurMessageHandlerSpy Spy { get; } = new();

    internal ServiceProvider ServiceProvider { get; private set; } = null!;

    internal OutboxProcessor<TContext> Processor => ServiceProvider.GetRequiredService<OutboxProcessor<TContext>>();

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

    /// <summary>
    /// Enregistre <typeparamref name="TContext" /> et <see cref="DbContext" /> sur le provider testé.
    /// </summary>
    protected abstract void AddDbContext(IServiceCollection services);

    /// <summary>
    /// Prépare la base une fois le conteneur construit.
    /// </summary>
    protected virtual void InitializeDatabase(IServiceProvider serviceProvider)
    {
    }

    internal void ConfigureOutbox(Action<OutboxOptions> configure)
    {
        ServiceProvider.Dispose();
        ServiceProvider = CreateOutboxProvider(configure);
    }

    private ServiceProvider CreateOutboxProvider(Action<OutboxOptions>? configure = null)
    {
        var serviceProvider = CreateServiceCollection(services =>
        {
            services.AddLogging();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton(Spy);
            AddDbContext(services);
            services.AddRepositories();
            services.AddOutbox<TContext>(options =>
                    {
                        options.InstanceId = InstanceId;
                        configure?.Invoke(options);
                    })
                    .AddOutboxHandler<ErreurMessage, ErreurMessageHandler>("connecteur.erreur");
        });
        InitializeDatabase(serviceProvider);
        return serviceProvider;
    }

    /// <summary>
    /// Crée un processeur d'une autre instance, partageant la même base.
    /// </summary>
    internal OutboxProcessor<TContext> CreateProcessor(string instanceId)
    {
        var options = ServiceProvider.GetRequiredService<OutboxOptions>();
        var otherOptions = new OutboxOptions
        {
            InstanceId = instanceId,
            BatchSize = options.BatchSize,
            LeaseDuration = options.LeaseDuration,
            MaxAttempts = options.MaxAttempts,
            MinRetryDelay = options.MinRetryDelay,
            MaxRetryDelay = options.MaxRetryDelay,
            JsonSerializerOptions = options.JsonSerializerOptions
        };

        return new OutboxProcessor<TContext>(ServiceProvider.GetRequiredService<IServiceScopeFactory>(),
                                             ServiceProvider.GetRequiredService<OutboxTypeRegistry>(),
                                             ServiceProvider.GetRequiredService<IOutboxFailureClassifier>(),
                                             otherOptions,
                                             Clock,
                                             NullLogger<OutboxProcessor<TContext>>.Instance);
    }

    internal async Task<Guid> EnqueueAsync<TMessage>(TMessage message) where TMessage : notnull
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxWriter>().EnqueueIsolatedAsync(message, CancellationToken.None);
    }

    /// <summary>
    /// Enregistre le message puis avance l'horloge d'une milliseconde : deux messages de même clé écrits au même instant
    /// n'ont pas d'ordre garanti.
    /// </summary>
    internal async Task<Guid> EnqueueAsync<TMessage>(TMessage message, string orderingKey) where TMessage : notnull
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var id = await scope.ServiceProvider.GetRequiredService<IOutboxWriter>().EnqueueIsolatedAsync(message, orderingKey, CancellationToken.None);
        Clock.Advance(TimeSpan.FromMilliseconds(1));
        return id;
    }

    internal async Task<T> WithAdminAsync<T>(Func<IOutboxAdmin, Task<T>> action)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IOutboxAdmin>());
    }

    internal async Task<List<OutboxMessage>> GetMessagesAsync()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        return await context.Set<OutboxMessage>().ToListAsync();
    }

    internal async Task<OutboxMessage> GetMessageAsync(Guid id)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        return await context.Set<OutboxMessage>().SingleAsync(m => m.Id == id);
    }

    internal async Task AddMessagesAsync(params OutboxMessage[] messages)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        context.Set<OutboxMessage>().AddRange(messages);
        await context.SaveChangesAsync();
    }
}
