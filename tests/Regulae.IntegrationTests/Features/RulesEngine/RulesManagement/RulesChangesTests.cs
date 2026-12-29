namespace Regulae.IntegrationTests.Features.RulesEngine.RulesManagement
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Builder;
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
        public async Task UpdateRuleAsync_ConditionDoesNotExist_ThrowsAndKeepsRule()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await rulesEngine.AddRuleAsync(CreateRule("A", ConditionName), RuleAddPriorityOption.AtLargestNumber);
            var updatedRule = CreateRule("A", "Missing");
            updatedRule.Priority = 1;

            // Act
            var act = async () => await rulesEngine.UpdateRuleAsync(updatedRule);

            // Assert
            await act.Should().ThrowAsync<ArgumentOutOfRangeException>().WithMessage("*'Missing' does not exist*");
            var conditions = await rulesEngine.GetUniqueConditionsAsync(RulesetName, DateTime.MinValue, DateTime.MaxValue);
            conditions.Should().Equal(ConditionName);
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
            var rules = await rulesEngine.SearchAsync(new SearchArgs<string, string>(RulesetName, DateTime.MinValue, DateTime.MaxValue));
            return rules.OrderBy(r => r.Priority).Select(r => (r.Name, r.Priority)).ToArray();
        }
    }
}
