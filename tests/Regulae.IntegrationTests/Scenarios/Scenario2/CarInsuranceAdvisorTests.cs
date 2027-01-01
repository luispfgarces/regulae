namespace Regulae.IntegrationTests.Scenarios.Scenario2
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario2;
    using Regulae.Providers.InMemory;

    public class CarInsuranceAdvisorTests : CarInsuranceAdvisorTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
