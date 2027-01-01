namespace Regulae.IntegrationTests.Scenarios.Scenario4
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario4;
    using Regulae.Providers.InMemory;

    public class DiscountCampaignTests : DiscountCampaignTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
