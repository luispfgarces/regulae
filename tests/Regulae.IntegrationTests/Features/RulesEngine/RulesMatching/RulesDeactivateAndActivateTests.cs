namespace Regulae.IntegrationTests.Features.RulesEngine.RulesMatching
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Features.RulesEngine.RulesMatching;
    using Regulae.Providers.InMemory;

    public class RulesDeactivateAndActivateTests : RulesDeactivateAndActivateTestsBase
    {
        protected override Task<IRulesDataSource> CreateDataSourceAsync()
            => Task.FromResult<IRulesDataSource>(new InMemoryProviderRulesDataSource(new InMemoryRulesStorage(), new RuleFactory()));
    }
}
