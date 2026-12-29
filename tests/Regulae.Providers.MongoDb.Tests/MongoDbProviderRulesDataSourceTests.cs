namespace Regulae.Providers.MongoDb.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using FluentAssertions;
    using MongoDB.Driver;
    using MongoDB.Driver.Core.Clusters;
    using Moq;
    using Regulae;
    using Regulae.Providers.MongoDb;
    using Regulae.Providers.MongoDb.DataModel;
    using Regulae.Providers.MongoDb.Tests.TestStubs;
    using Xunit;

    public class MongoDbProviderRulesDataSourceTests
    {
        [Fact]
        public async Task CreateRulesetAsync_GivenRulesetName_InsertsRulesetOnCollection()
        {
            // Arrange
            var ruleset = nameof(RulesetNames.RulesetSample);
            RulesetDataModel actual = null;
            var rulesetsCollection = Mock.Of<IMongoCollection<RulesetDataModel>>();
            Mock.Get(rulesetsCollection)
                .Setup(x => x.InsertOneAsync(It.IsAny<RulesetDataModel>(), It.IsAny<InsertOneOptions>(), It.IsAny<CancellationToken>()))
                .Callback<RulesetDataModel, InsertOneOptions, CancellationToken>((r, _, _) => actual = r);

            var mongoDatabase = Mock.Of<IMongoDatabase>();
            Mock.Get(mongoDatabase)
                .Setup(x => x.GetCollection<RulesetDataModel>(It.IsAny<string>(), null))
                .Returns(rulesetsCollection);

            var mongoClient = Mock.Of<IMongoClient>();
            Mock.Get(mongoClient)
                .Setup(x => x.GetDatabase(It.IsAny<string>(), null))
                .Returns(mongoDatabase);

            var mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "TestDatabaseName",
                RulesCollectionName = "TestCollectionName"
            };

            var ruleFactory = Mock.Of<IRuleFactory>();

            var mongoDbProviderRulesDataSource = new MongoDbProviderRulesDataSource(
                mongoClient,
                mongoDbProviderSettings,
                ruleFactory);

            // Act
            await mongoDbProviderRulesDataSource.CreateRulesetAsync(ruleset);

            // Assert
            actual.Should().NotBeNull();
            actual.Name.Should().Be(ruleset);
            actual.Id.Should().NotBeEmpty();
            actual.Creation.Should().BeWithin(TimeSpan.FromSeconds(5)).Before(DateTime.UtcNow);
        }

        [Fact]
        public async Task GetRulesAsync_GivenRulesetAndDatesInterval_ReturnsCollectionOfRules()
        {
            // Arrange
            var ruleset = RulesetNames.RulesetSample.ToString();
            var dateBegin = new DateTime(2020, 03, 01);
            var dateEnd = new DateTime(2020, 04, 01);

            var ruleDataModels = new List<RuleDataModel>
            {
                new()
                {
                    Name = "Rule 1"
                },
                new()
                {
                    Name = "Rule 2"
                }
            };

            var fetchedRulesCursor = Mock.Of<IAsyncCursor<RuleDataModel>>();
            Mock.Get(fetchedRulesCursor)
                .SetupSequence(x => x.MoveNextAsync(default))
                .ReturnsAsync(true)
                .ReturnsAsync(false);
            Mock.Get(fetchedRulesCursor)
                .SetupGet(x => x.Current)
                .Returns(ruleDataModels);
            Mock.Get(fetchedRulesCursor)
                .Setup(x => x.Dispose());

            var rulesCollection = Mock.Of<IMongoCollection<RuleDataModel>>();
            Mock.Get(rulesCollection)
                .Setup(x => x.FindAsync<RuleDataModel>(It.IsAny<FilterDefinition<RuleDataModel>>(), It.IsAny<FindOptions<RuleDataModel>>(), default))
                .ReturnsAsync(fetchedRulesCursor);

            var mongoDatabase = Mock.Of<IMongoDatabase>();
            Mock.Get(mongoDatabase)
                .Setup(x => x.GetCollection<RuleDataModel>(It.IsAny<string>(), null))
                .Returns(rulesCollection);

            var mongoClient = Mock.Of<IMongoClient>();
            Mock.Get(mongoClient)
                .Setup(x => x.GetDatabase(It.IsAny<string>(), null))
                .Returns(mongoDatabase);

            var mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "TestDatabaseName",
                RulesCollectionName = "TestCollectionName"
            };

            var ruleFactory = Mock.Of<IRuleFactory>();
            Mock.Get(ruleFactory)
                .Setup(x => x.CreateRule(It.IsAny<RuleDataModel>()))
                .Returns<RuleDataModel>(x => Rule.Create(x.Name)
                    .InRuleset("test ruleset")
                    .SetContent(new object())
                    .Since(dateBegin)
                    .Build()
                    .Rule);

            var mongoDbProviderRulesDataSource = new MongoDbProviderRulesDataSource(
                mongoClient,
                mongoDbProviderSettings,
                ruleFactory);

            // Act
            var rules = await mongoDbProviderRulesDataSource.GetRulesAsync(ruleset, dateBegin, dateEnd);

            // Assert
            rules.Should().NotBeNull()
                .And.HaveCount(2);
        }

        [Fact]
        public async Task GetRulesetsAsync_NoConditions_ReturnsCollectionOfRulesets()
        {
            // Arrange
            var rulesetDataModels = new[]
            {
                new RulesetDataModel
                {
                    Creation = DateTime.UtcNow,
                    Id = Guid.NewGuid(),
                    Name = nameof(RulesetNames.RulesetSample),
                },
            };

            var fetchedRulesCursor = Mock.Of<IAsyncCursor<RulesetDataModel>>();
            Mock.Get(fetchedRulesCursor)
                .SetupSequence(x => x.MoveNextAsync(default))
                .ReturnsAsync(true)
                .ReturnsAsync(false);
            Mock.Get(fetchedRulesCursor)
                .SetupGet(x => x.Current)
                .Returns(rulesetDataModels);
            Mock.Get(fetchedRulesCursor)
                .Setup(x => x.Dispose());

            var rulesetsCollection = Mock.Of<IMongoCollection<RulesetDataModel>>();
            Mock.Get(rulesetsCollection)
                .Setup(x => x.FindAsync(It.IsAny<FilterDefinition<RulesetDataModel>>(), It.IsAny<FindOptions<RulesetDataModel, RulesetDataModel>>(), default))
                .ReturnsAsync(fetchedRulesCursor);

            var mongoDatabase = Mock.Of<IMongoDatabase>();
            Mock.Get(mongoDatabase)
                .Setup(x => x.GetCollection<RulesetDataModel>(It.IsAny<string>(), null))
                .Returns(rulesetsCollection);

            var mongoClient = Mock.Of<IMongoClient>();
            Mock.Get(mongoClient)
                .Setup(x => x.GetDatabase(It.IsAny<string>(), null))
                .Returns(mongoDatabase);

            var mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "TestDatabaseName",
                RulesCollectionName = "TestCollectionName"
            };

            var ruleFactory = Mock.Of<IRuleFactory>();

            var mongoDbProviderRulesDataSource = new MongoDbProviderRulesDataSource(
                mongoClient,
                mongoDbProviderSettings,
                ruleFactory);

            // Act
            var actual = await mongoDbProviderRulesDataSource.GetRulesetsAsync();

            // Assert
            actual.Should().NotBeNull()
                .And.HaveCount(1)
                .And.Contain(r => string.Equals(r.Value.Name, nameof(RulesetNames.RulesetSample), StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(ClusterType.Standalone, 2, 0, false)]
        [InlineData(ClusterType.ReplicaSet, 1, 0, false)]
        [InlineData(ClusterType.ReplicaSet, 2, 0, true)]
        [InlineData(ClusterType.ReplicaSet, 0, 1, true)]
        [InlineData(ClusterType.Sharded, 2, 0, true)]
        public async Task SaveRulesAsync_GivenClusterType_UsesTransactionOnlyWhenNeededAndSupported(ClusterType clusterType, int updatesCount, int priorityChangesCount, bool usesTransaction)
        {
            // Arrange
            var rulesCollection = new Mock<IMongoCollection<RuleDataModel>>();
            var mongoDatabase = new Mock<IMongoDatabase>();
            mongoDatabase.Setup(x => x.GetCollection<RuleDataModel>(It.IsAny<string>(), null)).Returns(rulesCollection.Object);
            var cluster = new Mock<ICluster>();
            cluster.Setup(x => x.Description).Returns(new ClusterDescription(new ClusterId(), false, null, clusterType, []));
            var session = new Mock<IClientSessionHandle>();
            var mongoClient = new Mock<IMongoClient>();
            mongoClient.Setup(x => x.GetDatabase(It.IsAny<string>(), null)).Returns(mongoDatabase.Object);
            mongoClient.Setup(x => x.Cluster).Returns(cluster.Object);
            mongoClient.Setup(x => x.StartSessionAsync(It.IsAny<ClientSessionOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(session.Object);
            var ruleFactory = new Mock<IRuleFactory>();
            ruleFactory.Setup(x => x.CreateRule(It.IsAny<Rule>())).Returns<Rule>(r => new RuleDataModel { Name = r.Name });
            var dataSource = new MongoDbProviderRulesDataSource(
                mongoClient.Object,
                new MongoDbProviderSettings { DatabaseName = "TestDatabaseName", RulesCollectionName = "TestCollectionName" },
                ruleFactory.Object);
            var rulesToUpdate = Enumerable.Range(1, updatesCount)
                .Select(i => Rule.Create($"Rule {i}").InRuleset("Ruleset").SetContent("c").Since(DateTime.UtcNow).Build().Rule)
                .ToArray();
            var priorityChanges = Enumerable.Range(1, priorityChangesCount).ToDictionary(i => $"Moved rule {i}", i => i);

            // Act
            await dataSource.SaveRulesAsync(new RulesBatch("Ruleset", [], rulesToUpdate, priorityChanges));

            // Assert
            session.Verify(
                x => x.WithTransactionAsync(
                    It.IsAny<Func<IClientSessionHandle, CancellationToken, Task<BulkWriteResult<RuleDataModel>>>>(),
                    It.Is<TransactionOptions>(o => o.ReadPreference == ReadPreference.Primary),
                    It.IsAny<CancellationToken>()),
                usesTransaction ? Times.Once() : Times.Never());
            rulesCollection.Verify(
                x => x.BulkWriteAsync(It.Is<IEnumerable<WriteModel<RuleDataModel>>>(w => w.Count() == updatesCount), It.IsAny<BulkWriteOptions>(), It.IsAny<CancellationToken>()),
                usesTransaction ? Times.Never() : Times.Once());
        }
    }
}
