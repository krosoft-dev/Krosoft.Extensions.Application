using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Krosoft.Extensions.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

[TestClass]
public class OutboxWriterTests : OutboxBaseTest
{
    [TestMethod]
    public async Task Enqueue_SansSaveChanges_NePersisteRien()
    {
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var writer = scope.ServiceProvider.GetRequiredService<IOutboxWriter>();
            writer.Enqueue(new ErreurMessage("E01", "API injoignable"));
        }

        Check.That(await GetMessagesAsync()).IsEmpty();
    }

    [TestMethod]
    public async Task Enqueue_AvecSaveChangesDeLUnitOfWork_PersisteLeMessageEnAttente()
    {
        Guid id;
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var writer = scope.ServiceProvider.GetRequiredService<IOutboxWriter>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            id = writer.Enqueue(new ErreurMessage("E01", "API injoignable"));
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }

        var message = await GetMessageAsync(id);
        Check.That(message.Type).IsEqualTo("connecteur.erreur");
        Check.That(message.State).IsEqualTo(OutboxMessageState.Pending);
        Check.That(message.AttemptCount).IsEqualTo(0);
        Check.That(message.NextAttemptAt).IsEqualTo(Clock.GetUtcNow());
        Check.That(message.CreatedAt).IsEqualTo(Clock.GetUtcNow());
        Check.That(message.Payload).IsEqualTo("{\"code\":\"E01\",\"libelle\":\"API injoignable\"}");
        Check.That(id.Version).IsEqualTo(7);
    }

    [TestMethod]
    public async Task Enqueue_TypeSansHandler_UtiliseLeNomDuTypeCommeCle()
    {
        Guid id;
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var writer = scope.ServiceProvider.GetRequiredService<IOutboxWriter>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            id = writer.Enqueue(new StatutMessage("Traité"));
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }

        Check.That((await GetMessageAsync(id)).Type).IsEqualTo(nameof(StatutMessage));
    }

    [TestMethod]
    public async Task EnqueueIsolatedAsync_ContexteCourantSale_PersisteUniquementLeMessage()
    {
        Guid id;
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var writer = scope.ServiceProvider.GetRequiredService<IOutboxWriter>();
            var context = scope.ServiceProvider.GetRequiredService<DbContext>();
            context.Set<OutboxMessage>().Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "brouillon", Payload = "{}" });

            id = await writer.EnqueueIsolatedAsync(new ErreurMessage("E02", "Timeout"), CancellationToken.None);
        }

        var messages = await GetMessagesAsync();
        Check.That(messages).HasSize(1);
        Check.That(messages[0].Id).IsEqualTo(id);
        Check.That(messages[0].Type).IsEqualTo("connecteur.erreur");
    }
}
