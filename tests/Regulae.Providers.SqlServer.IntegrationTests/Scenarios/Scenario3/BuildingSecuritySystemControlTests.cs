namespace Regulae.Providers.SqlServer.IntegrationTests.Scenarios.Scenario3
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario3;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class BuildingSecuritySystemControlTests : BuildingSecuritySystemControlTestsBase
    {
        private readonly SqlServerFixture fixture;

        public BuildingSecuritySystemControlTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
