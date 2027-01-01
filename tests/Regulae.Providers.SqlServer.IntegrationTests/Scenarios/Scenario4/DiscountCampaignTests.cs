namespace Regulae.Providers.SqlServer.IntegrationTests.Scenarios.Scenario4
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario4;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class DiscountCampaignTests : DiscountCampaignTestsBase
    {
        private readonly SqlServerFixture fixture;

        public DiscountCampaignTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
