using Krosoft.Extensions.Application.Outbox.Interfaces;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Correspondance entre les clés stables des messages et leurs dispatchers.
/// </summary>
internal sealed class OutboxTypeRegistry
{
    private readonly Dictionary<string, IOutboxMessageDispatcher> _byKey;
    private readonly Dictionary<Type, string> _keysByType;

    public OutboxTypeRegistry(IEnumerable<IOutboxMessageDispatcher> dispatchers)
    {
        var list = dispatchers.ToList();
        _byKey = list.ToDictionary(d => d.Type, StringComparer.Ordinal);
        _keysByType = list.ToDictionary(d => d.MessageType, d => d.Type);
    }

    /// <summary>
    /// Clé déclarée pour <paramref name="messageType" />, ou le nom du type à défaut d'enregistrement.
    /// </summary>
    public string GetKey(Type messageType) =>
        _keysByType.TryGetValue(messageType, out var key) ? key : messageType.Name;

    /// <summary>
    /// Dispatcher enregistré pour la clé, ou <c>null</c>.
    /// </summary>
    public IOutboxMessageDispatcher? Find(string type) =>
        _byKey.GetValueOrDefault(type);
}
