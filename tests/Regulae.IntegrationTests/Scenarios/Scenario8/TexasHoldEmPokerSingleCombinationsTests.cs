namespace Regulae.IntegrationTests.Scenarios.Scenario8
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario8;
    using Regulae.Providers.InMemory;

    public class TexasHoldEmPokerSingleCombinationsTests : TexasHoldEmPokerSingleCombinationsTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
