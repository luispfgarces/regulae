namespace Regulae.IntegrationTests.Scenarios.Scenario5
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario5;
    using Regulae.Providers.InMemory;

    public class BestServerTests : BestServerTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
