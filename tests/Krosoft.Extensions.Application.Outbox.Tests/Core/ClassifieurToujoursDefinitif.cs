using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

internal sealed class ClassifieurToujoursDefinitif : IOutboxFailureClassifier
{
    public OutboxFailureKind Classify(Exception exception) => OutboxFailureKind.Permanent;
}
