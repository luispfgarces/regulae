namespace Regulae.Providers.MongoDb.IntegrationTests.Features.Providers
{
    using System;
    using System.Threading.Tasks;
    using FluentAssertions;
    using MongoDB.Bson;
    using MongoDB.Driver;
    using Regulae;
    using Regulae.Providers.MongoDb;
    using Xunit;

    public sealed class MongoDbRulesDataSourceInitializerTests : IDisposable
    {
        private static readonly string[] DatabaseNames = ["regulae-tests-initializer-1", "regulae-tests-initializer-2"];

        private readonly MongoClient mongoClient = new($"mongodb://{SettingsProvider.GetMongoDbHost()}:27017");

        public MongoDbRulesDataSourceInitializerTests()
        {
            this.Dispose();
        }

        public void Dispose()
        {
            foreach (var databaseName in DatabaseNames)
            {
                this.mongoClient.DropDatabase(databaseName);
            }
        }

        [Fact]
        public async Task SetMongoDbDataSource_ManyDatabasesInTheSameProcess_CreatesIndexesInEachOne()
        {
            // Act
            foreach (var databaseName in DatabaseNames)
            {
                this.SetMongoDbDataSource(databaseName, "rules");
            }

            // Assert
            foreach (var databaseName in DatabaseNames)
            {
                (await this.CountIndexesAsync(databaseName, "rules")).Should().Be(3, "{0} has the id index and two others", databaseName);
            }
        }

        [Fact]
        public async Task SetMongoDbDataSource_OtherCollectionsInTheSameDatabase_CreatesIndexesInEachOne()
        {
            // Act
            this.SetMongoDbDataSource(DatabaseNames[0], "rules");
            this.SetMongoDbDataSource(DatabaseNames[0], "other-rules");

            // Assert
            (await this.CountIndexesAsync(DatabaseNames[0], "other-rules")).Should().Be(3);
        }

        private async Task<int> CountIndexesAsync(string databaseName, string collectionName)
        {
            var indexes = await this.mongoClient.GetDatabase(databaseName).GetCollection<BsonDocument>(collectionName).Indexes.ListAsync();
            return (await indexes.ToListAsync()).Count;
        }

        private void SetMongoDbDataSource(string databaseName, string rulesCollectionName)
            => RulesEngineBuilder.CreateRulesEngine().SetMongoDbDataSource(
                this.mongoClient,
                new MongoDbProviderSettings { DatabaseName = databaseName, RulesCollectionName = rulesCollectionName });
    }
}
