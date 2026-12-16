using Krosoft.Extensions.Application.Outbox.Tests.Core;
using Krosoft.Extensions.Data.EntityFramework.InMemory.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Krosoft.Extensions.Application.Outbox.Tests.Services;

[TestClass]
public class OutboxOrderingKeyInMemoryTests : OutboxOrderingKeyTests<TestOutboxContext>
{
    protected override void AddDbContext(IServiceCollection services)
    {
        services.AddDbContextInMemory<TestOutboxContext>(true);
    }
}
