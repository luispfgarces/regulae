namespace Regulae.Providers.MongoDb.IntegrationTests.Features.RulesEngine.RulesManagement
{
    using System;
    using System.Collections.Concurrent;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using MongoDB.Driver;
    using MongoDB.Driver.Core.Events;
    using Regulae;
    using Regulae.Providers.MongoDb;
    using Regulae.Providers.MongoDb.IntegrationTests;
    using Xunit;

    public sealed class RulesChangesTests : IDisposable
    {
        private static readonly string[] WriteCommands = ["update", "insert"];

        private readonly ConcurrentQueue<string> commandsStarted = new();
        private readonly MongoClient mongoClient;
        private readonly MongoDbProviderSettings mongoDbProviderSettings;
        private readonly IRulesEngine rulesEngine;

        public RulesChangesTests()
        {
            var settings = MongoClientSettings.FromConnectionString($"mongodb://{SettingsProvider.GetMongoDbHost()}:27017");
            settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(e => this.commandsStarted.Enqueue(e.CommandName));
            this.mongoClient = new MongoClient(settings);
            this.mongoDbProviderSettings = new MongoDbProviderSettings
            {
                DatabaseName = "regulae-tests",
                RulesCollectionName = "rules-changes-rules",
                RulesetsCollectionName = "rules-changes-rulesets",
                ConditionsCollectionName = "rules-changes-conditions",
            };
            this.rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetMongoDbDataSource(this.mongoClient, this.mongoDbProviderSettings)
                .Build();
        }

        [Fact]
        public async Task AddRuleAsync_AtSmallestNumber_ShiftsOtherRulesWithOneUpdateCommand()
        {
            // Arrange
            await this.rulesEngine.CreateRulesetAsync("Sales");
            foreach (var name in new[] { "A", "B", "C" })
            {
                await this.rulesEngine.AddRuleAsync(CreateRule("Sales", name, name), RuleAddPriorityOption.AtLargestNumber);
            }

            this.commandsStarted.Clear();

            // Act
            await this.rulesEngine.AddRuleAsync(CreateRule("Sales", "D", "D"), RuleAddPriorityOption.AtSmallestNumber);

            // Assert
            this.commandsStarted.Where(c => WriteCommands.Contains(c)).Should().Equal("insert", "update");
            (await this.GetRulesAsync("Sales")).Should().Equal("D:1:D", "A:2:A", "B:3:B", "C:4:C");
        }

        [Fact]
        public async Task AddRuleAsync_NameUsedInAnotherRuleset_FailsWithoutShiftingPriorities()
        {
            // Arrange
            await this.rulesEngine.CreateRulesetAsync("Sales");
            await this.rulesEngine.CreateRulesetAsync("Returns");
            await this.rulesEngine.AddRuleAsync(CreateRule("Returns", "Taken", "Taken"), RuleAddPriorityOption.AtLargestNumber);
            await this.rulesEngine.AddRuleAsync(CreateRule("Sales", "A", "A"), RuleAddPriorityOption.AtLargestNumber);
            await this.rulesEngine.AddRuleAsync(CreateRule("Sales", "B", "B"), RuleAddPriorityOption.AtLargestNumber);

            // Act: MongoDB documents use the rule name as id, so names are unique across rulesets.
            var act = async () => await this.rulesEngine.AddRuleAsync(CreateRule("Sales", "Taken", "Taken"), RuleAddPriorityOption.AtSmallestNumber);

            // Assert
            await act.Should().ThrowAsync<MongoException>();
            (await this.GetRulesAsync("Sales")).Should().Equal("A:1:A", "B:2:B");
        }

        [Fact]
        public async Task UpdateRuleAsync_NewPriorityAndContent_ShiftsRulesInBetweenAndKeepsContent()
        {
            // Arrange
            await this.rulesEngine.CreateRulesetAsync("Sales");
            foreach (var name in new[] { "A", "B", "C" })
            {
                await this.rulesEngine.AddRuleAsync(CreateRule("Sales", name, "before"), RuleAddPriorityOption.AtLargestNumber);
            }

            var updatedRule = CreateRule("Sales", "A", "after");
            updatedRule.Priority = 2;

            // Act
            var result = await this.rulesEngine.UpdateRuleAsync(updatedRule);

            // Assert
            result.IsSuccess.Should().BeTrue();
            (await this.GetRulesAsync("Sales")).Should().Equal("B:1:before", "A:2:before", "C:3:before");
        }

        public void Dispose()
        {
            var mongoDatabase = this.mongoClient.GetDatabase(this.mongoDbProviderSettings.DatabaseName);
            mongoDatabase.DropCollection(this.mongoDbProviderSettings.RulesCollectionName);
            mongoDatabase.DropCollection(this.mongoDbProviderSettings.RulesetsCollectionName);
            mongoDatabase.DropCollection(this.mongoDbProviderSettings.ConditionsCollectionName);
        }

        private static Rule CreateRule(string ruleset, string name, string content) => Rule.Create(name)
            .InRuleset(ruleset)
            .SetContent(content)
            .Since(DateTime.Parse("2020-01-01Z"))
            .Build()
            .Rule;

        private async Task<string[]> GetRulesAsync(string ruleset)
        {
            var rules = await this.rulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.Parse("2020-01-01Z"), DateTime.Parse("2030-01-01Z")));
            return rules.OrderBy(r => r.Priority).Select(r => $"{r.Name}:{r.Priority}:{r.ContentContainer.GetContentAs<string>()}").ToArray();
        }
    }
}
