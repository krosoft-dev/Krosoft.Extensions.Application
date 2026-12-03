using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

[TestClass]
public class OutboxDrainerHostedServiceTests : OutboxBaseTest
{
    [TestMethod]
    public async Task RunOnceAsync_PlusieursLots_DraineToutEtPurgeLesEnvoyesAnciens()
    {
        ConfigureOutbox(o => o.BatchSize = 2);
        await AddMessagesAsync(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = "connecteur.erreur",
            Payload = "{}",
            State = OutboxMessageState.Sent,
            CreatedAt = Clock.GetUtcNow().AddDays(-10),
            NextAttemptAt = Clock.GetUtcNow().AddDays(-10),
            SentAt = Clock.GetUtcNow().AddDays(-10)
        });
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var writer = scope.ServiceProvider.GetRequiredService<IOutboxWriter>();
            for (var i = 0; i < 5; i++)
            {
                await writer.EnqueueIsolatedAsync(new ErreurMessage($"E0{i}", "x"), CancellationToken.None);
            }
        }

        var drainer = ServiceProvider.GetServices<IHostedService>().OfType<OutboxDrainerHostedService<TestOutboxContext>>().Single();
        await drainer.RunOnceAsync(CancellationToken.None);

        var messages = await GetMessagesAsync();
        Check.That(Spy.Appels).HasSize(5);
        Check.That(messages).HasSize(5);
        Check.That(messages.All(m => m.State == OutboxMessageState.Sent)).IsTrue();
    }
}
