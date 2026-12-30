namespace Regulae.Providers.MongoDb.IntegrationTests.Features.Providers
{
    using System;
    using System.Threading.Tasks;
    using MongoDB.Driver;
    using Regulae;
    using Regulae.IntegrationTests.Common.Features.Providers;
    using Regulae.Providers.MongoDb;
    using Regulae.Providers.MongoDb.Serialization;
    using Xunit;

    public sealed class MongoDbRulesDataSourceTests : RulesDataSourceTestsBase, IDisposable
    {
        private const string DatabaseName = "regulae-tests-data-source";

        private readonly MongoClient mongoClient = new($"mongodb://{SettingsProvider.GetMongoDbHost()}:27017");

        public void Dispose() => this.mongoClient.DropDatabase(DatabaseName);

        [Fact(Skip = "The tests run on a standalone MongoDB server, which has no transactions.")]
        public override Task SaveRulesAsync_FailureMidway_SavesNothing() => base.SaveRulesAsync_FailureMidway_SavesNothing();

        protected override async Task<IRulesDataSource> CreateDataSourceAsync()
        {
            var settings = new MongoDbProviderSettings { DatabaseName = DatabaseName };
            await this.mongoClient.DropDatabaseAsync(DatabaseName);
            await MongoDbRulesDataSourceInitializer.InitializeAsync(this.mongoClient, settings);
            return new MongoDbProviderRulesDataSource(
                this.mongoClient, settings, new RuleFactory(new DynamicToStrongTypeContentSerializationProvider()));
        }
    }
}
