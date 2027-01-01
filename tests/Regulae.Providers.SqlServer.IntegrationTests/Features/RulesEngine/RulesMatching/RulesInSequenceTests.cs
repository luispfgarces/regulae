namespace Regulae.Providers.SqlServer.IntegrationTests.Features.RulesEngine.RulesMatching
{
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.IntegrationTests.Common.Features.RulesEngine.RulesMatching;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class RulesInSequenceTests : RulesInSequenceTestsBase
    {
        private readonly SqlServerFixture fixture;

        public RulesInSequenceTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        protected override Task<IRulesDataSource> CreateDataSourceAsync() => this.fixture.CreateDataSourceAsync();
    }
}
