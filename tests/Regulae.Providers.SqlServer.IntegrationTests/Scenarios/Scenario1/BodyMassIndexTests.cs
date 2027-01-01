namespace Regulae.Providers.SqlServer.IntegrationTests.Scenarios.Scenario1
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Scenarios.Scenario1;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class BodyMassIndexTests : BodyMassIndexTestsBase
    {
        private readonly SqlServerFixture fixture;

        public BodyMassIndexTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
