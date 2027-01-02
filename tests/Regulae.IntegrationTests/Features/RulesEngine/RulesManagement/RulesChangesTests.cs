namespace Regulae.IntegrationTests.Features.RulesEngine.RulesManagement
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Builder;
    using Regulae.ConditionNodes;
    using Regulae.Providers.InMemory;
    using Xunit;

    public class RulesChangesTests
    {
        private const string ConditionName = "Country";
        private const string RulesetName = "Sales";

        [Fact]
        public async Task AddRuleAsync_ManyAtTheSameTime_GivesEachRuleItsOwnPriority()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            var options = new[]
            {
                RuleAddPriorityOption.AtSmallestNumber,
                RuleAddPriorityOption.AtLargestNumber,
                RuleAddPriorityOption.AtNumber(5),
            };

            // Act
            await Task.WhenAll(Enumerable.Range(0, 60)
                .Select(i => Task.Run(() => rulesEngine.AddRuleAsync(CreateRule($"Rule {i}", ConditionName), options[i % options.Length]))));

            // Assert
            (await GetPrioritiesAsync(rulesEngine)).Select(r => r.Priority).Should().Equal(Enumerable.Range(1, 60));
        }

        [Fact]
        public async Task UpdateRuleAsync_NewPriority_ShiftsRulesInBetween()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            foreach (var name in new[] { "A", "B", "C", "D" })
            {
                await rulesEngine.AddRuleAsync(CreateRule(name, ConditionName), RuleAddPriorityOption.AtLargestNumber);
            }

            var movedRule = CreateRule("A", ConditionName);
            movedRule.Priority = 3;

            // Act
            var result = await rulesEngine.UpdateRuleAsync(movedRule);

            // Assert
            result.IsSuccess.Should().BeTrue();
            (await GetPrioritiesAsync(rulesEngine)).Should().Equal(("B", 1), ("C", 2), ("A", 3), ("D", 4));
        }

        [Fact]
        public async Task UpdateRuleAsync_RuleBuiltAgain_ChangesOnlyPriorityDateEndAndActive()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await rulesEngine.AddRuleAsync(CreateRule("A", ConditionName), RuleAddPriorityOption.AtLargestNumber);
            var dateEnd = DateTime.Parse("2021-01-01Z");
            var rebuiltRule = Rule.Create("A")
                .InRuleset(RulesetName)
                .SetContent("Other content")
                .Since(DateTime.Parse("2020-06-01Z"))
                .Until(dateEnd)
                .ApplyWhen("Missing", Operators.Equal, "ES")
                .Build()
                .Rule;
            rebuiltRule.Priority = 1;

            // Act
            var deactivateResult = await rulesEngine.DeactivateRuleAsync(rebuiltRule);
            var rulesAfterDeactivate = await SearchAllAsync(rulesEngine);
            var activateResult = await rulesEngine.ActivateRuleAsync(rebuiltRule);

            // Assert
            deactivateResult.IsSuccess.Should().BeTrue();
            rulesAfterDeactivate.Should().ContainSingle().Which.Active.Should().BeFalse();
            activateResult.IsSuccess.Should().BeTrue();
            var rule = (await SearchAllAsync(rulesEngine)).Should().ContainSingle().Subject;
            rule.DateEnd.Should().Be(dateEnd);
            rule.DateBegin.Should().Be(DateTime.Parse("2020-01-01Z"));
            rule.ContentContainer.GetContentAs<string>().Should().Be("A");
            rule.RootCondition.Should().BeOfType<ValueConditionNode>().Which.Condition.Should().Be(ConditionName);
        }

        [Fact]
        public async Task UpdateRuleAsync_DateEndBeforeStoredDateBegin_Fails()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await rulesEngine.AddRuleAsync(CreateRule("A", ConditionName), RuleAddPriorityOption.AtLargestNumber);
            var rebuiltRule = Rule.Create("A")
                .InRuleset(RulesetName)
                .SetContent("A")
                .Since(DateTime.Parse("2018-01-01Z"))
                .Until(DateTime.Parse("2019-01-01Z"))
                .Build()
                .Rule;
            rebuiltRule.Priority = 1;

            // Act
            var result = await rulesEngine.UpdateRuleAsync(rebuiltRule);

            // Assert
            result.IsSuccess.Should().BeFalse();
            (await SearchAllAsync(rulesEngine)).Single().DateEnd.Should().BeNull();
        }

        [Fact]
        public async Task ReorderRulesAsync_AllRules_ChangesPrioritiesAndMatchedRule()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await AddRulesAsync(rulesEngine, "A", "B", "C");
            await rulesEngine.DeactivateRuleAsync((await SearchAllAsync(rulesEngine)).Single(r => r.Name == "B"));
            var conditions = new Dictionary<string, object> { [ConditionName] = "PT" };
            var matchBefore = await rulesEngine.MatchOneAsync(RulesetName, DateTime.Parse("2020-06-01Z"), conditions);

            // Act
            var result = await rulesEngine.ReorderRulesAsync(RulesetName, ["C", "B", "A"]);

            // Assert
            result.IsSuccess.Should().BeTrue();
            (await GetPrioritiesAsync(rulesEngine)).Should().Equal(("C", 1), ("B", 2), ("A", 3));
            var matchAfter = await rulesEngine.MatchOneAsync(RulesetName, DateTime.Parse("2020-06-01Z"), conditions);
            new[] { matchBefore.Name, matchAfter.Name }.Should().BeEquivalentTo("A", "C");
            matchAfter.Name.Should().NotBe(matchBefore.Name);
        }

        [Fact]
        public async Task ReorderRulesAsync_WhileRulesAreAdded_KeepsPrioritiesUnique()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await AddRulesAsync(rulesEngine, "A", "B", "C");

            // Act
            await Task.WhenAll(Enumerable.Range(0, 40).Select(i => Task.Run(() => i % 2 == 0
                ? rulesEngine.AddRuleAsync(CreateRule($"Rule {i}", ConditionName), RuleAddPriorityOption.AtSmallestNumber)
                : rulesEngine.ReorderRulesAsync(RulesetName, ["C", "B", "A"]))));

            // Assert
            (await GetPrioritiesAsync(rulesEngine)).Select(r => r.Priority).Should().Equal(Enumerable.Range(1, 23));
        }

        [Fact]
        public async Task ReorderRulesAsync_SomeRulesMissing_FailsAndChangesNothing()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await AddRulesAsync(rulesEngine, "A", "B", "C");

            // Act
            var result = await rulesEngine.ReorderRulesAsync(RulesetName, ["C", "A"]);

            // Assert
            result.IsSuccess.Should().BeFalse();
            (await GetPrioritiesAsync(rulesEngine)).Should().Equal(("A", 1), ("B", 2), ("C", 3));
        }

        [Fact]
        public async Task ReorderRulesAsync_InvalidArguments_Throws()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();

            // Act
            var blankRuleset = () => rulesEngine.ReorderRulesAsync(" ", []);
            var nullNames = () => rulesEngine.ReorderRulesAsync(RulesetName, null!);

            // Assert
            (await blankRuleset.Should().ThrowAsync<ArgumentNullException>()).Which.ParamName.Should().Be("ruleset");
            (await nullNames.Should().ThrowAsync<ArgumentNullException>()).Which.ParamName.Should().Be("ruleNames");
        }

        [Fact]
        public async Task CreateConditionAsync_NameAlreadyExists_FailsAndKeepsCondition()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();

            // Act
            var result = await rulesEngine.CreateConditionAsync(ConditionName, DataTypes.Integer);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("R0031");
            (await rulesEngine.GetConditionsAsync())[ConditionName].DataType.Should().Be(DataTypes.String);
        }

        [Fact]
        public async Task AddRuleAsync_ConditionDoesNotExist_FailsAndAddsNothing()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();

            // Act
            var result = await rulesEngine.AddRuleAsync(CreateRule("A", "Missing"), RuleAddPriorityOption.AtLargestNumber);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("R0030");
            (await SearchAllAsync(rulesEngine)).Should().BeEmpty();
        }

        private static async Task AddRulesAsync(IRulesEngine rulesEngine, params string[] names)
        {
            foreach (var name in names)
            {
                await rulesEngine.AddRuleAsync(CreateRule(name, ConditionName), RuleAddPriorityOption.AtLargestNumber);
            }
        }

        private static Rule CreateRule(string name, string conditionName) => Rule.Create(name)
            .InRuleset(RulesetName)
            .SetContent(name)
            .Since(DateTime.Parse("2020-01-01Z"))
            .ApplyWhen(conditionName, Operators.Equal, "PT")
            .Build()
            .Rule;

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            await rulesEngine.CreateRulesetAsync(RulesetName);
            await rulesEngine.CreateConditionAsync(ConditionName, DataTypes.String);
            return rulesEngine;
        }

        private static async Task<(string Name, int Priority)[]> GetPrioritiesAsync(IRulesEngine rulesEngine)
        {
            var rules = await SearchAllAsync(rulesEngine);
            return rules.OrderBy(r => r.Priority).Select(r => (r.Name, r.Priority)).ToArray();
        }

        private static Task<IReadOnlyCollection<Rule>> SearchAllAsync(IRulesEngine rulesEngine)
            => rulesEngine.SearchAsync(new SearchArgs<string, string>(RulesetName, DateTime.MinValue, DateTime.MaxValue));
    }
}
