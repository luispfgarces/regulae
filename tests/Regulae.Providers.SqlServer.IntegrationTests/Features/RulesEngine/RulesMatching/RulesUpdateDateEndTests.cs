namespace Regulae.Providers.SqlServer.IntegrationTests.Features.RulesEngine.RulesMatching
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Features.RulesEngine.RulesMatching;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class RulesUpdateDateEndTests : RulesUpdateDateEndTestsBase
    {
        private readonly SqlServerFixture fixture;

        public RulesUpdateDateEndTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
