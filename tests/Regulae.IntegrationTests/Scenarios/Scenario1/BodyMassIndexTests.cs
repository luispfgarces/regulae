namespace Regulae.IntegrationTests.Scenarios.Scenario1
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario1;
    using Regulae.Providers.InMemory;

    public class BodyMassIndexTests : BodyMassIndexTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
