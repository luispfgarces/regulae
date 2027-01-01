namespace Regulae.IntegrationTests.Features.RulesEngine.RulesMatching
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Generic;
    using Regulae.Providers.InMemory;
    using Xunit;

    public class RulesSearchActiveTests
    {
        private enum Conditions
        {
            Country = 1,
        }

        private enum Rulesets
        {
            Sales = 1,
        }

        [Theory]
        [InlineData(null, new[] { "Active", "Inactive" })]
        [InlineData(true, new[] { "Active" })]
        [InlineData(false, new[] { "Inactive" })]
        public async Task SearchAsync_GivenActiveFilter_FiltersByItOnlyWhenProvided(bool? active, string[] expected)
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            var dateBegin = DateTime.MinValue;
            var dateEnd = DateTime.MaxValue;
            var searchArgs = active.HasValue
                ? new SearchArgs<string, string>(nameof(Rulesets.Sales), dateBegin, dateEnd, active.Value)
                : new SearchArgs<string, string>(nameof(Rulesets.Sales), dateBegin, dateEnd);
            var genericSearchArgs = active.HasValue
                ? new SearchArgs<Rulesets, Conditions>(Rulesets.Sales, dateBegin, dateEnd, active.Value)
                : new SearchArgs<Rulesets, Conditions>(Rulesets.Sales, dateBegin, dateEnd);

            // Act
            var rules = await rulesEngine.SearchAsync(searchArgs);
            var genericRules = await new RulesEngine<Rulesets, Conditions>(rulesEngine).SearchAsync(genericSearchArgs);

            // Assert
            rules.Select(r => r.Name).Should().BeEquivalentTo(expected);
            genericRules.Select(r => r.Name).Should().BeEquivalentTo(expected);
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();
            await rulesEngine.CreateRulesetAsync(nameof(Rulesets.Sales));
            foreach (var active in new[] { true, false })
            {
                var rule = Rule.Create(active ? "Active" : "Inactive")
                    .InRuleset(nameof(Rulesets.Sales))
                    .SetContent("content")
                    .Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc))
                    .WithActive(active)
                    .Build()
                    .Rule;
                var result = await rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtLargestNumber);
                result.IsSuccess.Should().BeTrue();
            }

            return rulesEngine;
        }
    }
}
