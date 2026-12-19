namespace Regulae.Providers.MongoDb.IntegrationTests.Features.Serialization
{
    using FluentAssertions;
    using MongoDB.Bson;
    using MongoDB.Bson.Serialization;
    using MongoDB.Bson.Serialization.Serializers;
    using MongoDB.Driver;
    using Regulae;
    using Regulae.Providers.MongoDb;
    using Xunit;

    public class GuidSerializationTests
    {
        [Fact]
        public void SetMongoDbDataSource_GivenGuidRepresentation_DoesNotChangeApplicationWideGuidSerializer()
        {
            // Arrange
            var mongoClient = new MongoClient($"mongodb://{SettingsProvider.GetMongoDbHost()}:27017");
            var mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "regulae-tests",
                GuidRepresentation = GuidRepresentation.CSharpLegacy,
                RulesCollectionName = "guid-serialization-tests",
            };

            // Act
            _ = RulesEngineBuilder.CreateRulesEngine()
                .SetMongoDbDataSource(mongoClient, mongoDbProviderSettings)
                .Build();

            // Assert
            BsonSerializer.LookupSerializer<System.Guid>()
                .Should().BeOfType<GuidSerializer>()
                .Which.GuidRepresentation.Should().Be(GuidRepresentation.Unspecified);
        }

        [Fact]
        public void SetMongoDbDataSource_GivenUnspecifiedGuidRepresentation_ThrowsArgumentException()
        {
            // Arrange
            var mongoClient = new MongoClient($"mongodb://{SettingsProvider.GetMongoDbHost()}:27017");
            var mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "regulae-tests",
                GuidRepresentation = GuidRepresentation.Unspecified,
            };

            // Act
            var act = () => RulesEngineBuilder.CreateRulesEngine()
                .SetMongoDbDataSource(mongoClient, mongoDbProviderSettings);

            // Assert
            act.Should().Throw<System.ArgumentException>().Which.ParamName.Should().Be("mongoDbProviderSettings");
        }
    }
}
