using Krosoft.Extensions.Data.EntityFramework.InMemory.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Core;

/// <summary>
/// Outbox sur un contexte InMemory.
/// </summary>
public abstract class OutboxBaseTest : OutboxProviderBaseTest<TestOutboxContext>
{
    protected override void AddDbContext(IServiceCollection services)
    {
        services.AddDbContextInMemory<TestOutboxContext>(true);
    }
}
