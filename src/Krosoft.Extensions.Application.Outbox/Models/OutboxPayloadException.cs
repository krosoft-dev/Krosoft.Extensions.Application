using Krosoft.Extensions.Core.Models.Exceptions;

namespace Krosoft.Extensions.Application.Outbox.Models;

/// <summary>
/// Le payload d'un message ne peut pas être désérialisé vers le type déclaré pour sa clé.
/// </summary>
public class OutboxPayloadException(string erreur, Exception? innerException = null)
    : KrosoftTechnicalException(erreur, innerException);
