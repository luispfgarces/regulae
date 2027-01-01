namespace Regulae.WebUI.Tests.Services
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Services;
    using Xunit;

    public class RulesEngineExtensionsTests
    {
        [Fact]
        public async Task GetAllRulesAsync_GivenActiveAndInactiveRules_ReturnsAllOrderedByPriority()
        {
            // Arrange
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();
            await rulesEngine.CreateRulesetAsync("Discounts");
            await AddRuleAsync(rulesEngine, "First", active: true);
            await AddRuleAsync(rulesEngine, "Second", active: false);
            await AddRuleAsync(rulesEngine, "Third", active: true);

            // Act
            var rules = await rulesEngine.GetAllRulesAsync("Discounts");

            // Assert
            rules.Select(r => (r.Name, r.Active)).Should().Equal(("First", true), ("Second", false), ("Third", true));
        }

        private static async Task AddRuleAsync(IRulesEngine rulesEngine, string name, bool active)
        {
            var ruleResult = Rule.Create(name)
                .InRuleset("Discounts")
                .SetContent("content")
                .Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc))
                .WithActive(active)
                .Build();
            var result = await rulesEngine.AddRuleAsync(ruleResult.Rule, RuleAddPriorityOption.AtLargestNumber);
            result.IsSuccess.Should().BeTrue();
        }
    }
}
