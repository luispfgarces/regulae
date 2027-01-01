namespace Regulae.Providers.SqlServer.IntegrationTests.Scenarios.Scenario2
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario2;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class CarInsuranceAdvisorTests : CarInsuranceAdvisorTestsBase
    {
        private readonly SqlServerFixture fixture;

        public CarInsuranceAdvisorTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
