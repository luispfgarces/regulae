namespace Regulae.Providers.SqlServer.IntegrationTests.Scenarios.Scenario5
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario5;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class BestServerTests : BestServerTestsBase
    {
        private readonly SqlServerFixture fixture;

        public BestServerTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
