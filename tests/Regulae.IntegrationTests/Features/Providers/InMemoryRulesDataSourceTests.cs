namespace Regulae.IntegrationTests.Features.Providers
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Features.Providers;
    using Regulae.Providers.InMemory;

    public class InMemoryRulesDataSourceTests : RulesDataSourceTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
