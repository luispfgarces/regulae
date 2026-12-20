namespace Regulae.Providers.MongoDb.IntegrationTests.Features.RulesEngine.Compilation
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using MongoDB.Driver;
    using MongoDB.Driver.Core.Events;
    using Regulae;
    using Regulae.Providers.MongoDb;
    using Regulae.Providers.MongoDb.IntegrationTests;
    using Xunit;

    /// <summary>
    /// Ensures that the compiled evaluation strategy does not write rules back to MongoDB when
    /// matching, and still matches correctly when rules are rebuilt from the database on every
    /// fetch (no cache middleware).
    /// </summary>
    public sealed class CompiledEvaluationWithoutWriteBackTests : IDisposable
    {
        private const string ConditionName = "Country";
        private const string RulesetName = "CompiledEvaluation";
        private static readonly string[] WriteCommands = { "update", "findAndModify", "insert", "delete" };

        private readonly ConcurrentQueue<string> commandsStarted = new();
        private readonly MongoClient mongoClient;
        private readonly MongoDbProviderSettings mongoDbProviderSettings;

        public CompiledEvaluationWithoutWriteBackTests()
        {
            var settings = MongoClientSettings.FromConnectionString($"mongodb://{SettingsProvider.GetMongoDbHost()}:27017");
            settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(e => this.commandsStarted.Enqueue(e.CommandName));
            this.mongoClient = new MongoClient(settings);
            this.mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "regulae-tests",
                RulesCollectionName = "compiled-evaluation-rules",
                RulesetsCollectionName = "compiled-evaluation-rulesets",
                ConditionsCollectionName = "compiled-evaluation-conditions",
            };
        }

        [Fact]
        public async Task MatchOneAsync_GivenCompiledStrategyWithoutCache_MatchesRepeatedlyWithoutWritingRules()
        {
            // Arrange
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetMongoDbDataSource(this.mongoClient, this.mongoDbProviderSettings)
                .Configure(options => options.UseEvaluationStrategy(EvaluationStrategies.Compiled))
                .Build();

            await rulesEngine.CreateRulesetAsync(RulesetName);
            await rulesEngine.CreateConditionAsync(ConditionName, DataTypes.String);

            foreach (var (name, country, priority) in new[] { ("Portugal rule", "PT", 1), ("Spain rule", "ES", 2) })
            {
                var rule = Rule.Create(name)
                    .InRuleset(RulesetName)
                    .SetContent(name)
                    .Since(DateTime.Parse("2020-01-01Z"))
                    .ApplyWhen(ConditionName, Operators.Equal, country)
                    .Build()
                    .Rule;
                (await rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtNumber(priority))).IsSuccess.Should().BeTrue();
            }

            var matchDate = DateTime.Parse("2020-06-01Z");
            this.commandsStarted.Clear();

            // Act
            var matches = new List<Rule>();
            for (var i = 0; i < 3; i++)
            {
                matches.Add(await rulesEngine.MatchOneAsync(RulesetName, matchDate, new Dictionary<string, object> { { ConditionName, "PT" } }));
                matches.Add(await rulesEngine.MatchOneAsync(RulesetName, matchDate, new Dictionary<string, object> { { ConditionName, "ES" } }));
            }

            // Assert
            matches.Select(r => r.Name).Should().Equal(
                "Portugal rule", "Spain rule", "Portugal rule", "Spain rule", "Portugal rule", "Spain rule");
            this.commandsStarted.Should().NotContain(c => WriteCommands.Contains(c), "matching must not write rules back to the data source");
        }

        public void Dispose()
        {
            var mongoDatabase = this.mongoClient.GetDatabase(this.mongoDbProviderSettings.DatabaseName);
            mongoDatabase.DropCollection(this.mongoDbProviderSettings.RulesCollectionName);
            mongoDatabase.DropCollection(this.mongoDbProviderSettings.RulesetsCollectionName);
            mongoDatabase.DropCollection(this.mongoDbProviderSettings.ConditionsCollectionName);
        }
    }
}
