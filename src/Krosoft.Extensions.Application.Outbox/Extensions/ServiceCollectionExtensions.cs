using Krosoft.Extensions.Application.Outbox.Configurations;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Core.Models.Exceptions;
using Krosoft.Extensions.Core.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Krosoft.Extensions.Application.Outbox.Extensions;

/// <summary>
/// Enregistrement de l'outbox dans le conteneur DI.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre l'outbox stockée dans <typeparamref name="TContext" /> : <see cref="IOutboxWriter" />, <see cref="IOutboxAdmin" />,
    /// le classifieur d'échecs par défaut et le drainer en tâche de fond.
    /// Le contexte doit être enregistré par ailleurs et appeler <see cref="ModelBuilderExtensions.ApplyOutboxConfiguration" />.
    /// </summary>
    public static IServiceCollection AddOutbox<TContext>(this IServiceCollection services,
                                                         Action<OutboxOptions>? configure = null)
        where TContext : DbContext
    {
        var options = new OutboxOptions();
        configure?.Invoke(options);
        Validate(options);

        services.AddOutboxAdmin<TContext>();
        services.AddSingleton(options);
        services.TryAddSingleton<IOutboxFailureClassifier, OutboxFailureClassifier>();
        services.TryAddSingleton<OutboxTypeRegistry>();
        services.TryAddScoped<IOutboxWriter, OutboxWriter<TContext>>();
        services.TryAddSingleton<OutboxProcessor<TContext>>();
        services.AddHostedService<OutboxDrainerHostedService<TContext>>();

        return services;
    }

    /// <summary>
    /// Enregistre uniquement <see cref="IOutboxAdmin" /> sur l'outbox stockée dans <typeparamref name="TContext" />, sans drainer ni options.
    /// Destinée aux processus qui administrent l'outbox (supervision, rejeu) sans la drainer, par exemple une API qui n'a pas les handlers.
    /// </summary>
    public static IServiceCollection AddOutboxAdmin<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IOutboxAdmin, OutboxAdmin<TContext>>();

        return services;
    }

    /// <summary>
    /// Enregistre le handler des messages <typeparamref name="TMessage" />.
    /// </summary>
    /// <param name="services">Services.</param>
    /// <param name="type">Clé stable stockée dans la colonne <c>type</c>. Par défaut le nom du type : à fixer explicitement avant tout renommage.</param>
    public static IServiceCollection AddOutboxHandler<TMessage, THandler>(this IServiceCollection services,
                                                                          string? type = null)
        where THandler : class, IOutboxHandler<TMessage>
    {
        var key = string.IsNullOrWhiteSpace(type) ? typeof(TMessage).Name : type;

        var registered = services.Where(d => d.ServiceType == typeof(IOutboxMessageDispatcher))
                                 .Select(d => d.ImplementationInstance)
                                 .OfType<IOutboxMessageDispatcher>();
        foreach (var dispatcher in registered)
        {
            if (dispatcher.Type == key || dispatcher.MessageType == typeof(TMessage))
            {
                throw new KrosoftTechnicalException($"Un handler d'outbox est déjà enregistré pour la clé '{dispatcher.Type}' ou le type '{dispatcher.MessageType.Name}'.");
            }
        }

        services.AddSingleton<IOutboxMessageDispatcher>(new OutboxMessageDispatcher<TMessage>(key));
        services.AddScoped<IOutboxHandler<TMessage>, THandler>();

        return services;
    }

    /// <summary>
    /// Remplace la classification des échecs.
    /// </summary>
    public static IServiceCollection AddOutboxFailureClassifier<TClassifier>(this IServiceCollection services)
        where TClassifier : class, IOutboxFailureClassifier
    {
        services.Replace(ServiceDescriptor.Singleton<IOutboxFailureClassifier, TClassifier>());
        return services;
    }

    private static void Validate(OutboxOptions options)
    {
        Guard.IsNotNull(nameof(options.InstanceId), options.InstanceId);
        Guard.IsNotNull(nameof(options.JsonSerializerOptions), options.JsonSerializerOptions);

        var errors = new List<string>();
        if (options.PollingInterval <= TimeSpan.Zero) errors.Add($"{nameof(options.PollingInterval)} doit être strictement positif.");
        if (options.BatchSize <= 0) errors.Add($"{nameof(options.BatchSize)} doit être strictement positif.");
        if (options.LeaseDuration <= TimeSpan.Zero) errors.Add($"{nameof(options.LeaseDuration)} doit être strictement positif.");
        if (options.MaxAttempts <= 0) errors.Add($"{nameof(options.MaxAttempts)} doit être strictement positif.");
        if (options.MinRetryDelay <= TimeSpan.Zero) errors.Add($"{nameof(options.MinRetryDelay)} doit être strictement positif.");
        if (options.MaxRetryDelay < options.MinRetryDelay) errors.Add($"{nameof(options.MaxRetryDelay)} doit être supérieur ou égal à {nameof(options.MinRetryDelay)}.");
        if (options.SentRetention <= TimeSpan.Zero) errors.Add($"{nameof(options.SentRetention)} doit être strictement positif.");
        if (options.PurgeInterval <= TimeSpan.Zero) errors.Add($"{nameof(options.PurgeInterval)} doit être strictement positif.");
        if (options.InstanceId.Length > OutboxMessageConfiguration.LockedByMaxLength) errors.Add($"{nameof(options.InstanceId)} ne doit pas dépasser {OutboxMessageConfiguration.LockedByMaxLength} caractères.");

        if (errors.Count > 0)
        {
            throw new KrosoftTechnicalException(errors.ToHashSet());
        }
    }
}
