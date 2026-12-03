using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Interfaces;

/// <summary>
/// Détermine si l'échec d'un handler est passager ou définitif.
/// </summary>
public interface IOutboxFailureClassifier
{
    /// <summary>
    /// Classe l'exception levée par le traitement d'un message.
    /// </summary>
    OutboxFailureKind Classify(Exception exception);
}
