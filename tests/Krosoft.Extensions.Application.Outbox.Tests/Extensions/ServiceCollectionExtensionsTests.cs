using Krosoft.Extensions.Application.Outbox.Extensions;
using Krosoft.Extensions.Application.Outbox.Interfaces;
using Krosoft.Extensions.Application.Outbox.Models;
using Krosoft.Extensions.Application.Outbox.Services;
using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Krosoft.Extensions.Core.Models.Exceptions;
using Krosoft.Extensions.Testing;
using Microsoft.Extensions.DependencyInjection;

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
