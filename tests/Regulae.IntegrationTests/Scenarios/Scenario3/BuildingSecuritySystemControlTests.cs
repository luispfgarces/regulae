namespace Regulae.IntegrationTests.Scenarios.Scenario3
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario3;
    using Regulae.Providers.InMemory;

    public class BuildingSecuritySystemControlTests : BuildingSecuritySystemControlTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
