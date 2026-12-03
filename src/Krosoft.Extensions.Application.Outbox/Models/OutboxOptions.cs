using System.Text.Json;

namespace Krosoft.Extensions.Application.Outbox.Models;

/// <summary>
/// Options de l'outbox.
/// </summary>
public sealed class OutboxOptions
{
    /// <summary>
    /// Intervalle entre deux passages du drainer. 10 secondes par défaut.
    /// </summary>
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Nombre maximum de messages pris en bail par lot. 50 par défaut.
    /// </summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>
    /// Durée du bail posé sur un lot : passé ce délai, une autre instance peut reprendre les messages. 5 minutes par défaut.
    /// </summary>
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Nombre maximum de tentatives avant le passage en échec définitif. 20 par défaut.
    /// </summary>
    public int MaxAttempts { get; set; } = 20;

    /// <summary>
    /// Délai avant la première nouvelle tentative, doublé à chaque échec. 30 secondes par défaut.
    /// </summary>
    public TimeSpan MinRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Délai maximum entre deux tentatives. 1 heure par défaut.
    /// </summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Durée de conservation des messages envoyés avant leur purge. 7 jours par défaut.
    /// </summary>
    public TimeSpan SentRetention { get; set; } = TimeSpan.FromDays(7);

    /// <summary>
    /// Intervalle entre deux purges des messages envoyés. 1 heure par défaut.
    /// </summary>
    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Identifiant de l'instance, écrit dans <c>locked_by</c> (200 caractères maximum). Par défaut : nom de la machine suivi d'un suffixe aléatoire.
    /// </summary>
    public string InstanceId { get; set; } = $"{Environment.MachineName}-{Guid.NewGuid():N}";

    /// <summary>
    /// Options de sérialisation des payloads.
    /// </summary>
    public JsonSerializerOptions JsonSerializerOptions { get; set; } = new(JsonSerializerDefaults.Web);
}
