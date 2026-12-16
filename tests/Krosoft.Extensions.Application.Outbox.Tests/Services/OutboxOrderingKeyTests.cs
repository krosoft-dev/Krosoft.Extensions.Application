using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Krosoft.Extensions.Core.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

/// <summary>
/// Scénarios de la clé d'ordonnancement, joués sur chaque provider par les classes dérivées.
/// </summary>
public abstract class OutboxOrderingKeyTests<TContext> : OutboxProviderBaseTest<TContext>
    where TContext : DbContext
{
    private const string Cle = "document-1";
    private const string AutreCle = "document-2";

    private void EchouerUneFoisSur(string code, Exception exception)
    {
        var dejaEchoue = false;
        Spy.PendantTraitement = message =>
        {
            if (message.Code == code && !dejaEchoue)
            {
                dejaEchoue = true;
                throw exception;
            }
        };
    }

    private Task<int> CountBlockedAsync() => WithAdminAsync(admin => admin.CountBlockedAsync(CancellationToken.None));

    [TestMethod]
    public async Task DrainAsync_MemeCleAvecEchecPassager_TraiteDansLOrdreDEnregistrement()
    {
        EchouerUneFoisSur("Transmis", new HttpRequestException("503 Service Unavailable"));
        var transmis = await EnqueueAsync(new ErreurMessage("Transmis", "x"), Cle);
        var envoye = await EnqueueAsync(new ErreurMessage("Sent", "x"), Cle);

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
        Check.That((await GetMessageAsync(transmis)).AttemptCount).IsEqualTo(1);

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(0);
        Check.That(await CountBlockedAsync()).IsEqualTo(0);

        Clock.Advance(TimeSpan.FromSeconds(30));
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);

        Check.That(Spy.Appels.Select(a => a.Message.Code)).ContainsExactly("Transmis", "Transmis", "Sent");
        Check.That(Spy.Appels.Select(a => a.Context.OrderingKey)).ContainsExactly(Cle, Cle, Cle);
        Check.That((await GetMessageAsync(transmis)).State).IsEqualTo(OutboxMessageState.Sent);
        Check.That((await GetMessageAsync(envoye)).State).IsEqualTo(OutboxMessageState.Sent);
    }

    [TestMethod]
    public async Task DrainAsync_TeteEnEchecDefinitif_BloqueSaCleJusquALaRelance()
    {
        EchouerUneFoisSur("Transmis", new KrosoftFunctionalException("Transition refusée."));
        var transmis = await EnqueueAsync(new ErreurMessage("Transmis", "x"), Cle);
        var envoye = await EnqueueAsync(new ErreurMessage("Sent", "x"), Cle);
        var sansCle = await EnqueueAsync(new ErreurMessage("SansCle", "x"));

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(2);
        Check.That((await GetMessageAsync(transmis)).State).IsEqualTo(OutboxMessageState.PermanentFailure);
        Check.That((await GetMessageAsync(sansCle)).State).IsEqualTo(OutboxMessageState.Sent);

        Clock.Advance(TimeSpan.FromHours(2));
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(0);
        Check.That(await CountBlockedAsync()).IsEqualTo(1);

        Check.That(await WithAdminAsync(admin => admin.RequeueAsync(transmis, CancellationToken.None))).IsTrue();
        Check.That(await CountBlockedAsync()).IsEqualTo(0);

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);

        Check.That(Spy.Appels.Where(a => a.Context.OrderingKey == Cle).Select(a => a.Message.Code)).ContainsExactly("Transmis", "Transmis", "Sent");
        Check.That((await GetMessageAsync(envoye)).State).IsEqualTo(OutboxMessageState.Sent);
    }

    [TestMethod]
    public async Task DrainAsync_TeteEnEchecDefinitifSupprimee_DebloqueLaCle()
    {
        EchouerUneFoisSur("Transmis", new KrosoftFunctionalException("Transition refusée."));
        var transmis = await EnqueueAsync(new ErreurMessage("Transmis", "x"), Cle);
        var envoye = await EnqueueAsync(new ErreurMessage("Sent", "x"), Cle);

        await Processor.DrainAsync(CancellationToken.None);
        Check.That(await CountBlockedAsync()).IsEqualTo(1);

        Check.That(await WithAdminAsync(admin => admin.DeleteAsync(transmis, CancellationToken.None))).IsTrue();

        Check.That(await CountBlockedAsync()).IsEqualTo(0);
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
        Check.That((await GetMessagesAsync()).Select(m => m.Id)).ContainsExactly(envoye);
        Check.That((await GetMessageAsync(envoye)).State).IsEqualTo(OutboxMessageState.Sent);
    }

    [TestMethod]
    public async Task DrainAsync_ClesDifferentes_SontTraiteesIndependamment()
    {
        EchouerUneFoisSur("A1", new HttpRequestException("503 Service Unavailable"));
        var a1 = await EnqueueAsync(new ErreurMessage("A1", "x"), Cle);
        var b1 = await EnqueueAsync(new ErreurMessage("B1", "x"), AutreCle);
        var a2 = await EnqueueAsync(new ErreurMessage("A2", "x"), Cle);
        var b2 = await EnqueueAsync(new ErreurMessage("B2", "x"), AutreCle);

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(2);
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(1);
        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(0);

        Check.That(Spy.Appels.Select(a => a.Message.Code)).IsEquivalentTo("A1", "B1", "B2");
        Check.That(Spy.Appels[^1].Message.Code).IsEqualTo("B2");
        Check.That((await GetMessageAsync(a1)).State).IsEqualTo(OutboxMessageState.Pending);
        Check.That((await GetMessageAsync(b1)).State).IsEqualTo(OutboxMessageState.Sent);
        Check.That((await GetMessageAsync(b2)).State).IsEqualTo(OutboxMessageState.Sent);
        var bloque = await GetMessageAsync(a2);
        Check.That(bloque.State).IsEqualTo(OutboxMessageState.Pending);
        Check.That(bloque.AttemptCount).IsEqualTo(0);
    }

    [TestMethod]
    public async Task DrainAsync_SansCle_UnEchecNeBloquePasLesSuivants()
    {
        EchouerUneFoisSur("E01", new HttpRequestException("503 Service Unavailable"));
        var premier = await EnqueueAsync(new ErreurMessage("E01", "x"));
        var second = await EnqueueAsync(new ErreurMessage("E02", "x"));

        Check.That(await Processor.DrainAsync(CancellationToken.None)).IsEqualTo(2);

        Check.That((await GetMessageAsync(premier)).State).IsEqualTo(OutboxMessageState.Pending);
        Check.That((await GetMessageAsync(second)).State).IsEqualTo(OutboxMessageState.Sent);
        Check.That(Spy.Appels[1].Context.OrderingKey).IsNull();
    }

    [TestMethod]
    public async Task LeaseAsync_DeuxInstances_NePrennentJamaisDeuxMessagesDeMemeCle()
    {
        var premier = await EnqueueAsync(new ErreurMessage("E01", "x"), Cle);
        var second = await EnqueueAsync(new ErreurMessage("E02", "x"), Cle);
        var autre = await EnqueueAsync(new ErreurMessage("E03", "x"), AutreCle);
        var instanceA = Processor;
        var instanceB = CreateProcessor("instance-b");

        var bailA = await instanceA.LeaseAsync(CancellationToken.None);
        Check.That(bailA.Select(m => m.Id)).IsEquivalentTo(premier, autre);
        Check.That(await instanceB.LeaseAsync(CancellationToken.None)).IsEmpty();

        Clock.Advance(TimeSpan.FromMinutes(6));
        var bailB = await instanceB.LeaseAsync(CancellationToken.None);
        Check.That(bailB.Select(m => m.Id)).IsEquivalentTo(premier, autre);
        Check.That(await instanceA.LeaseAsync(CancellationToken.None)).IsEmpty();

        await instanceB.ProcessAsync(bailB.Single(m => m.Id == premier), CancellationToken.None);

        var suite = await instanceA.LeaseAsync(CancellationToken.None);
        Check.That(suite.Select(m => m.Id)).ContainsExactly(second);
    }

    [TestMethod]
    public async Task RunOnceAsync_PlusieursMessagesDeMemeCle_LesTraiteDansLOrdreEnUnPassage()
    {
        var codes = Enumerable.Range(0, 5).Select(i => $"E0{i}").ToList();
        foreach (var code in codes)
        {
            await EnqueueAsync(new ErreurMessage(code, "x"), Cle);
        }

        var drainer = ServiceProvider.GetServices<IHostedService>().OfType<OutboxDrainerHostedService<TContext>>().Single();
        await drainer.RunOnceAsync(CancellationToken.None);

        Check.That(Spy.Appels.Select(a => a.Message.Code)).ContainsExactly(codes);
        Check.That((await GetMessagesAsync()).All(m => m.State == OutboxMessageState.Sent)).IsTrue();
    }
}
