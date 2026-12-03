using System.Text.Json;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Aiguille les messages de type <typeparamref name="TMessage" /> vers <see cref="IOutboxHandler{TMessage}" />.
/// </summary>
internal sealed class OutboxMessageDispatcher<TMessage>(string type) : IOutboxMessageDispatcher
{
    public string Type { get; } = type;

    public Type MessageType => typeof(TMessage);

    public async Task DispatchAsync(IServiceProvider serviceProvider,
                                    string payload,
                                    OutboxMessageContext context,
                                    JsonSerializerOptions jsonSerializerOptions,
                                    CancellationToken cancellationToken)
    {
        TMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<TMessage>(payload, jsonSerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw new OutboxPayloadException($"Le payload du message '{context.Id}' ne peut pas être désérialisé en '{typeof(TMessage).Name}' : {ex.Message}", ex);
        }

        if (message is null)
        {
            throw new OutboxPayloadException($"Le payload du message '{context.Id}' est vide.");
        }

        var handler = serviceProvider.GetRequiredService<IOutboxHandler<TMessage>>();
        await handler.HandleAsync(message, context, cancellationToken);
    }
}
