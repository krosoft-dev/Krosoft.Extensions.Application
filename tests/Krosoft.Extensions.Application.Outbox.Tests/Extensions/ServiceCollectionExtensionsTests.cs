using Krosoft.Extensions.Application.Outbox.Extensions;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Krosoft.Extensions.Core.Models.Exceptions;
using Krosoft.Extensions.Testing;
using Krosoft.Extensions.Data.EntityFramework.InMemory.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Krosoft.Extensions.Application.Outbox.Tests.Extensions;

[TestClass]
public class ServiceCollectionExtensionsTests : BaseTest
{
    [TestMethod]
    public void AddOutboxHandler_CleDejaEnregistree_LeveUneException()
    {
        var services = new ServiceCollection();
        services.AddOutboxHandler<ErreurMessage, ErreurMessageHandler>("connecteur.erreur");

        Check.ThatCode(() => services.AddOutboxHandler<StatutMessage, StatutMessageHandler>("connecteur.erreur"))
             .Throws<KrosoftTechnicalException>();
    }

    [TestMethod]
    public void AddOutboxHandler_TypeDejaEnregistre_LeveUneException()
    {
        var services = new ServiceCollection();
        services.AddOutboxHandler<ErreurMessage, ErreurMessageHandler>();

        Check.ThatCode(() => services.AddOutboxHandler<ErreurMessage, ErreurMessageHandler>("autre.cle"))
             .Throws<KrosoftTechnicalException>();
    }

    [TestMethod]
    public void AddOutbox_OptionsInvalides_LeveUneException()
    {
        var services = new ServiceCollection();

        Check.ThatCode(() => services.AddOutbox<TestOutboxContext>(o => o.BatchSize = 0))
             .Throws<KrosoftTechnicalException>();
    }

    [TestMethod]
    public void AddOutboxAdmin_ResoutIOutboxAdminSansHostedService()
    {
        var services = new ServiceCollection();
        services.AddDbContextInMemory<TestOutboxContext>(true);
        services.AddOutboxAdmin<TestOutboxContext>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Check.That(scope.ServiceProvider.GetRequiredService<IOutboxAdmin>()).IsInstanceOf<OutboxAdmin<TestOutboxContext>>();
        Check.That(services.Where(d => d.ServiceType == typeof(IHostedService))).IsEmpty();
    }

    [TestMethod]
    public void AddOutbox_ResoutToujoursIOutboxAdmin()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContextInMemory<TestOutboxContext>(true);
        services.AddOutbox<TestOutboxContext>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Check.That(scope.ServiceProvider.GetRequiredService<IOutboxAdmin>()).IsInstanceOf<OutboxAdmin<TestOutboxContext>>();
        Check.That(services.Count(d => d.ServiceType == typeof(IOutboxAdmin))).IsEqualTo(1);
        Check.That(services.Where(d => d.ServiceType == typeof(IHostedService))).HasSize(1);
    }

    [TestMethod]
    public void AddOutboxFailureClassifier_RemplaceLeClassifieurParDefaut()
    {
        var services = new ServiceCollection();
        services.AddOutbox<TestOutboxContext>()
                .AddOutboxFailureClassifier<ClassifieurToujoursDefinitif>();

        using var provider = services.BuildServiceProvider();

        Check.That(provider.GetRequiredService<IOutboxFailureClassifier>()).IsInstanceOf<ClassifieurToujoursDefinitif>();
    }

    [TestMethod]
    public void OutboxFailureClassifier_ParDefaut_ClasseLesExceptions()
    {
        var classifier = new OutboxFailureClassifier();

        Check.That(classifier.Classify(new KrosoftFunctionalException("x"))).IsEqualTo(OutboxFailureKind.Permanent);
        Check.That(classifier.Classify(new OutboxPayloadException("x"))).IsEqualTo(OutboxFailureKind.Permanent);
        Check.That(classifier.Classify(new HttpRequestException("x"))).IsEqualTo(OutboxFailureKind.Transient);
        Check.That(classifier.Classify(new KrosoftTechnicalException("x"))).IsEqualTo(OutboxFailureKind.Transient);
    }
}
