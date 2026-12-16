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

    [TestMethod]
    public async Task DeleteAsync_MessageEnEchecDefinitif_LeSupprime()
    {
        var message = CreateMessage(OutboxMessageState.PermanentFailure);
        var autre = CreateMessage(OutboxMessageState.PermanentFailure);
        await AddMessagesAsync(message, autre);

        Check.That(await WithAdminAsync(admin => admin.DeleteAsync(message.Id, CancellationToken.None))).IsTrue();

        Check.That((await GetMessagesAsync()).Select(m => m.Id)).ContainsExactly(autre.Id);
    }

    [TestMethod]
    public async Task DeleteAsync_MessageEnAttente_NeLeSupprimePas()
    {
        var message = CreateMessage(OutboxMessageState.Pending);
        await AddMessagesAsync(message);

        Check.That(await WithAdminAsync(admin => admin.DeleteAsync(message.Id, CancellationToken.None))).IsFalse();
        Check.That(await GetMessagesAsync()).HasSize(1);
    }

    [TestMethod]
    public async Task CountBlockedAsync_MessagesDerriereUneTeteEnEchecDefinitif_LesCompte()
    {
        var tete = CreateMessage(OutboxMessageState.PermanentFailure, "document-1", 0);
        var bloque1 = CreateMessage(OutboxMessageState.Pending, "document-1", 1);
        var bloque2 = CreateMessage(OutboxMessageState.Pending, "document-1", 2);
        var autreCle = CreateMessage(OutboxMessageState.Pending, "document-2", 1);
        var anterieur = CreateMessage(OutboxMessageState.Pending, "document-3", 0);
        var echecSuivant = CreateMessage(OutboxMessageState.PermanentFailure, "document-3", 1);
        var sansCle = CreateMessage(OutboxMessageState.Pending, null, 3);
        await AddMessagesAsync(tete, bloque1, bloque2, autreCle, anterieur, echecSuivant, sansCle);

        Check.That(await WithAdminAsync(admin => admin.CountBlockedAsync(CancellationToken.None))).IsEqualTo(2);
    }

    private OutboxMessage CreateMessage(OutboxMessageState state, string? orderingKey, int minutes)
    {
        var message = CreateMessage(state);
        message.OrderingKey = orderingKey;
        message.CreatedAt = Clock.GetUtcNow().AddMinutes(minutes);
        return message;
    }
}
