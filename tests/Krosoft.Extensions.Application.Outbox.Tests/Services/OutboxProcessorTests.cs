using Krosoft.Extensions.Application.Outbox.Entities;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Krosoft.Extensions.Core.Models.Exceptions;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

[TestClass]
public class OutboxProcessorTests : OutboxBaseTest
{
    private OutboxProcessor<TestOutboxContext> Processor => ServiceProvider.GetRequiredService<OutboxProcessor<TestOutboxContext>>();

    private async Task<Guid> EnqueueAsync<TMessage>(TMessage message) where TMessage : notnull
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxWriter>().EnqueueIsolatedAsync(message, CancellationToken.None);
    }

    [TestMethod]
    public async Task DrainAsync_HandlerEnSucces_PasseLeMessageEnvoye()
    {
        var id = await EnqueueAsync(new ErreurMessage("E01", "API injoignable"));

        var count = await Processor.DrainAsync(CancellationToken.None);

        Check.That(count).IsEqualTo(1);
        Check.That(Spy.Appels).HasSize(1);
        Check.That(Spy.Appels[0].Message).IsEqualTo(new ErreurMessage("E01", "API injoignable"));
        Check.That(Spy.Appels[0].Context.Id).IsEqualTo(id);
        Check.That(Spy.Appels[0].Context.Attempt).IsEqualTo(1);

        var message = await GetMessageAsync(id);
        Check.That(message.State).IsEqualTo(OutboxMessageState.Sent);
        Check.That(message.SentAt).IsEqualTo(Clock.GetUtcNow());
        Check.That(message.LockedBy).IsNull();
        Check.That(message.LockedUntil).IsNull();
    }

    [TestMethod]
    public async Task DrainAsync_EchecPassager_ReplanifieAvecDelaiCroissant()
    {
        Spy.ExceptionALever = new HttpRequestException("503 Service Unavailable");
        var id = await EnqueueAsync(new ErreurMessage("E01", "API injoignable"));
        var depart = Clock.GetUtcNow();

        await Processor.DrainAsync(CancellationToken.None);

        var message = await GetMessageAsync(id);
        Check.That(message.State).IsEqualTo(OutboxMessageState.Pending);
        Check.That(message.AttemptCount).IsEqualTo(1);
        Check.That(message.NextAttemptAt).IsEqualTo(depart + TimeSpan.FromSeconds(30));
        Check.That(message.LastError).IsEqualTo("HttpRequestException : 503 Service Unavailable");
        Check.That(message.LockedBy).IsNull();

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(0);

        Clock.Advance(TimeSpan.FromSeconds(30));
        await Processor.DrainAsync(CancellationToken.None);

        message = await GetMessageAsync(id);
        Check.That(Spy.Appels).HasSize(2);
        Check.That(Spy.Appels[1].Context.Attempt).IsEqualTo(2);
        Check.That(message.AttemptCount).IsEqualTo(2);
        Check.That(message.NextAttemptAt).IsEqualTo(Clock.GetUtcNow() + TimeSpan.FromSeconds(60));
    }

    [TestMethod]
    public async Task DrainAsync_ExceptionFonctionnelle_PasseEnEchecDefinitif()
    {
        Spy.ExceptionALever = new KrosoftFunctionalException("Facture inconnue.");
        var id = await EnqueueAsync(new ErreurMessage("E01", "API injoignable"));

        await Processor.DrainAsync(CancellationToken.None);

        var message = await GetMessageAsync(id);
        Check.That(message.State).IsEqualTo(OutboxMessageState.PermanentFailure);
        Check.That(message.AttemptCount).IsEqualTo(1);
        Check.That(message.LastError).IsEqualTo("KrosoftFunctionalException : Facture inconnue.");
        Check.That(message.LockedBy).IsNull();
    }

    [TestMethod]
    public async Task DrainAsync_PayloadIllisible_PasseEnEchecDefinitifSansAppelerLeHandler()
    {
        await AddMessagesAsync(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = "connecteur.erreur",
            Payload = "pas du json",
            State = OutboxMessageState.Pending,
            NextAttemptAt = Clock.GetUtcNow(),
            CreatedAt = Clock.GetUtcNow()
        });

        await Processor.DrainAsync(CancellationToken.None);

        var message = (await GetMessagesAsync()).Single();
        Check.That(message.State).IsEqualTo(OutboxMessageState.PermanentFailure);
        Check.That(message.LastError).StartsWith("OutboxPayloadException");
        Check.That(Spy.Appels).IsEmpty();
    }

    [TestMethod]
    public async Task DrainAsync_MaxAttemptsAtteint_PasseEnEchecDefinitif()
    {
        ConfigureOutbox(o => o.MaxAttempts = 2);
        Spy.ExceptionALever = new TimeoutException("Délai dépassé.");
        var id = await EnqueueAsync(new ErreurMessage("E01", "API injoignable"));

        await Processor.DrainAsync(CancellationToken.None);
        Check.That((await GetMessageAsync(id)).State).IsEqualTo(OutboxMessageState.Pending);

        Clock.Advance(TimeSpan.FromMinutes(1));
        await Processor.DrainAsync(CancellationToken.None);

        var message = await GetMessageAsync(id);
        Check.That(message.State).IsEqualTo(OutboxMessageState.PermanentFailure);
        Check.That(message.AttemptCount).IsEqualTo(2);
        Check.That(message.LastError).IsEqualTo("TimeoutException : Délai dépassé.");
    }

    [TestMethod]
    public async Task DrainAsync_HandlerAbsent_PasseEnEchecDefinitifAvecMessageExplicite()
    {
        var id = await EnqueueAsync(new StatutMessage("Traité"));

        await Processor.DrainAsync(CancellationToken.None);

        var message = await GetMessageAsync(id);
        Check.That(message.State).IsEqualTo(OutboxMessageState.PermanentFailure);
        Check.That(message.LastError).IsEqualTo("Aucun handler enregistré pour le type de message 'StatutMessage'.");
    }

    [TestMethod]
    public async Task DrainAsync_MessageSousBailDUneAutreInstance_LIgnore()
    {
        await AddMessagesAsync(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = "connecteur.erreur",
            Payload = "{\"code\":\"E01\",\"libelle\":\"x\"}",
            State = OutboxMessageState.Pending,
            NextAttemptAt = Clock.GetUtcNow(),
            CreatedAt = Clock.GetUtcNow(),
            LockedBy = "autre-instance",
            LockedUntil = Clock.GetUtcNow().AddMinutes(1)
        });

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(0);

        Clock.Advance(TimeSpan.FromMinutes(2));
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
        Check.That(Spy.Appels).HasSize(1);
    }

    [TestMethod]
    public async Task DrainAsync_BailExpireEnCoursDeLot_AbandonneLesMessagesRestants()
    {
        ConfigureOutbox(o => o.LeaseDuration = TimeSpan.FromMinutes(1));
        Spy.PendantTraitement = _ => Clock.Advance(TimeSpan.FromMinutes(1));
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await EnqueueAsync(new ErreurMessage($"E0{i}", "x")));
        }

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(3);

        Check.That(Spy.Appels).HasSize(1);
        Check.That((await GetMessageAsync(ids[0])).State).IsEqualTo(OutboxMessageState.Sent);
        foreach (var id in ids.Skip(1))
        {
            var message = await GetMessageAsync(id);
            Check.That(message.State).IsEqualTo(OutboxMessageState.Pending);
            Check.That(message.AttemptCount).IsEqualTo(0);
        }

        Spy.PendantTraitement = null;
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(2);
        Check.That(Spy.Appels).HasSize(3);
    }

    [TestMethod]
    public async Task DrainAsync_LotPlein_NeTraiteQueBatchSizeMessages()
    {
        ConfigureOutbox(o => o.BatchSize = 2);
        for (var i = 0; i < 3; i++)
        {
            await EnqueueAsync(new ErreurMessage($"E0{i}", "x"));
        }

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(2);
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
    }

    [TestMethod]
    public void GetRetryDelay_TentativesSuccessives_DoubleJusquAuPlafond()
    {
        var delais = new[] { 1, 2, 3, 8, 50 }.Select(Processor.GetRetryDelay).ToList();

        Check.That(delais).ContainsExactly(TimeSpan.FromSeconds(30),
                                           TimeSpan.FromSeconds(60),
                                           TimeSpan.FromSeconds(120),
                                           TimeSpan.FromHours(1),
                                           TimeSpan.FromHours(1));
    }

    [TestMethod]
    public async Task PurgeAsync_MessagesEnvoyesAnciens_SupprimeUniquementCeuxHorsRetention()
    {
        var now = Clock.GetUtcNow();
        var ancien = CreateMessage(OutboxMessageState.Sent, now.AddDays(-8));
        var recent = CreateMessage(OutboxMessageState.Sent, now.AddDays(-6));
        var echec = CreateMessage(OutboxMessageState.PermanentFailure, null, now.AddDays(-30));
        var enAttente = CreateMessage(OutboxMessageState.Pending, null, now.AddDays(-30));
        await AddMessagesAsync(ancien, recent, echec, enAttente);

        var purged = await Processor.PurgeAsync(CancellationToken.None);

        Check.That(purged).IsEqualTo(1);
        Check.That((await GetMessagesAsync()).Select(m => m.Id)).IsEquivalentTo(recent.Id, echec.Id, enAttente.Id);
    }

    private static OutboxMessage CreateMessage(OutboxMessageState state, DateTimeOffset? sentAt, DateTimeOffset? createdAt = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Type = "connecteur.erreur",
            Payload = "{}",
            State = state,
            CreatedAt = createdAt ?? sentAt ?? DateTimeOffset.MinValue,
            NextAttemptAt = createdAt ?? sentAt ?? DateTimeOffset.MinValue,
            SentAt = sentAt
        };
}
