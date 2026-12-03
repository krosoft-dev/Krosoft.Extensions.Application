using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

[TestClass]
public class OutboxAdminTests : OutboxBaseTest
{
    private async Task<bool> RequeueAsync(Guid id)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxAdmin>().RequeueAsync(id, CancellationToken.None);
    }

    private OutboxMessage CreateMessage(OutboxMessageState state) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Type = "connecteur.erreur",
            Payload = "{}",
            State = state,
            AttemptCount = 5,
            LastError = "TimeoutException : Délai dépassé.",
            CreatedAt = Clock.GetUtcNow().AddDays(-1),
            NextAttemptAt = Clock.GetUtcNow().AddDays(-1)
        };

    [TestMethod]
    public async Task RequeueAsync_MessageEnEchecDefinitif_LeRemetEnAttenteImmediate()
    {
        var message = CreateMessage(OutboxMessageState.PermanentFailure);
        await AddMessagesAsync(message);

        var result = await RequeueAsync(message.Id);

        Check.That(result).IsTrue();
        var requeued = await GetMessageAsync(message.Id);
        Check.That(requeued.State).IsEqualTo(OutboxMessageState.Pending);
        Check.That(requeued.AttemptCount).IsEqualTo(0);
        Check.That(requeued.NextAttemptAt).IsEqualTo(Clock.GetUtcNow());
        Check.That(requeued.LastError).IsEqualTo("TimeoutException : Délai dépassé.");
    }

    [TestMethod]
    public async Task RequeueAsync_MessageEnvoye_NeLeModifiePas()
    {
        var message = CreateMessage(OutboxMessageState.Sent);
        await AddMessagesAsync(message);

        Check.That(await RequeueAsync(message.Id)).IsFalse();
        Check.That((await GetMessageAsync(message.Id)).State).IsEqualTo(OutboxMessageState.Sent);
    }

    [TestMethod]
    public async Task RequeueAsync_MessageInconnu_RetourneFaux()
    {
        Check.That(await RequeueAsync(Guid.NewGuid())).IsFalse();
    }
}
