namespace Regulae.Providers.SqlServer.IntegrationTests.Scenarios.Scenario8
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario8;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class TexasHoldEmPokerSingleCombinationsTests : TexasHoldEmPokerSingleCombinationsTestsBase
    {
        private readonly SqlServerFixture fixture;

        public TexasHoldEmPokerSingleCombinationsTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
