using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Core.Models.Exceptions;

namespace Krosoft.Extensions.Application.Outbox.Services;

/// <summary>
/// Classification par défaut : <see cref="KrosoftFunctionalException" /> et <see cref="OutboxPayloadException" /> sont définitives,
/// toute autre exception est passagère.
/// </summary>
public class OutboxFailureClassifier : IOutboxFailureClassifier
{
    /// <inheritdoc />
    public virtual OutboxFailureKind Classify(Exception exception) =>
        exception switch
        {
            KrosoftFunctionalException or OutboxPayloadException => OutboxFailureKind.Permanent,
            _ => OutboxFailureKind.Transient
        };
}
