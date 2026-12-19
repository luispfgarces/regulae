namespace Regulae.IntegrationTests.Features.RulesEngine.RulesMatching
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Extensions;
    using Regulae.IntegrationTests.Common.Features.Stubs;
    using Regulae.Providers.InMemory;
    using Xunit;

    /// <summary>
    /// Ensures that changing rules returned by the rules engine does not affect the rules kept
    /// internally (by the data source or by the cache), nor subsequent evaluations.
    /// </summary>
    public class ReturnedRulesIsolationTests
    {
        private static readonly DateTime MatchDate = UtcDate("2020-01-02Z");
        private static readonly string Ruleset = RulesetNames.Sample1.ToString();

        public static IEnumerable<object[]> EngineConfigurations => new[]
        {
            new object[] { EvaluationStrategies.Interpreted, false },
            new object[] { EvaluationStrategies.Interpreted, true },
            new object[] { EvaluationStrategies.Compiled, false },
            new object[] { EvaluationStrategies.Compiled, true },
        };

        [Theory]
        [MemberData(nameof(EngineConfigurations))]
        public async Task MatchManyAsync_GivenReturnedRulesAreChanged_SubsequentMatchesAreNotAffected(EvaluationStrategies evaluationStrategy, bool useCache)
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync(evaluationStrategy, useCache);
            var catConditions = CreateConditions("Cat");

            // Act
            var firstMatches = await rulesEngine.MatchManyAsync(Ruleset, MatchDate, catConditions);
            foreach (var rule in firstMatches)
            {
                Tamper(rule);
            }

            var secondMatches = await rulesEngine.MatchManyAsync(Ruleset, MatchDate, catConditions);

            // Assert
            secondMatches.Select(r => r.Name).Should().BeEquivalentTo(new[] { "Expected rule", "Other rule" }, o => o.WithStrictOrdering());
            secondMatches.Select(r => r.Priority).Should().BeEquivalentTo(new[] { 1, 2 }, o => o.WithStrictOrdering());
            secondMatches.Should().OnlyContain(r => r.DateEnd == null);
        }

        [Theory]
        [MemberData(nameof(EngineConfigurations))]
        public async Task MatchOneAsync_GivenReturnedRuleIsChanged_SubsequentMatchesAreNotAffected(EvaluationStrategies evaluationStrategy, bool useCache)
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync(evaluationStrategy, useCache);
            var catConditions = CreateConditions("Cat");
            var dogConditions = CreateConditions("Dog");

            // Act
            var firstMatch = await rulesEngine.MatchOneAsync(Ruleset, MatchDate, catConditions);
            Tamper(firstMatch);

            var secondMatch = await rulesEngine.MatchOneAsync(Ruleset, MatchDate, catConditions);
            var otherMatch = await rulesEngine.MatchOneAsync(Ruleset, MatchDate, dogConditions);

            // Assert
            firstMatch.Name.Should().Be("Expected rule");
            secondMatch.Should().NotBeSameAs(firstMatch);
            secondMatch.Name.Should().Be("Expected rule");
            secondMatch.Priority.Should().Be(1);
            secondMatch.DateEnd.Should().BeNull();
            otherMatch.Name.Should().Be("Other rule");
        }

        [Theory]
        [MemberData(nameof(EngineConfigurations))]
        public async Task SearchAsync_GivenReturnedRulesAreChanged_SubsequentSearchesAreNotAffected(EvaluationStrategies evaluationStrategy, bool useCache)
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync(evaluationStrategy, useCache);
            var searchArgs = new SearchArgs<string, string>(Ruleset, MatchDate, MatchDate.AddDays(1))
            {
                Conditions = CreateConditions("Cat"),
            };

            // Act
            var firstResults = await rulesEngine.SearchAsync(searchArgs);
            foreach (var rule in firstResults)
            {
                Tamper(rule);
            }

            var secondResults = await rulesEngine.SearchAsync(searchArgs);

            // Assert
            secondResults.Select(r => r.Name).Should().BeEquivalentTo(firstResults.Select(r => r.Name));
            secondResults.Should().OnlyContain(r => r.DateEnd == null);
            secondResults.Should().NotContain(r => firstResults.Contains(r));
        }

        private static IDictionary<string, object> CreateConditions(string condition1Value)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { ConditionNames.Condition1.ToString(), condition1Value },
            };

        private static async Task<IRulesEngine> CreateRulesEngineAsync(EvaluationStrategies evaluationStrategy, bool useCache)
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Configure(options =>
                {
                    options.UseEvaluationStrategy(evaluationStrategy);

                    if (useCache)
                    {
                        options.UseInMemoryCache(nameof(ReturnedRulesIsolationTests));
                    }
                })
                .Build();

            await rulesEngine.CreateRulesetAsync(Ruleset);
            await rulesEngine.CreateConditionAsync(ConditionNames.Condition1.ToString(), DataTypes.String);

            var expectedRule = Rule.Create("Expected rule")
                .InRuleset(Ruleset)
                .SetContent("Just as expected!")
                .Since(UtcDate("2020-01-01Z"))
                .ApplyWhen(ConditionNames.Condition1.ToString(), Operators.Equal, "Cat")
                .Build()
                .Rule;
            var otherRule = Rule.Create("Other rule")
                .InRuleset(Ruleset)
                .SetContent("Matches anything.")
                .Since(UtcDate("2020-01-01Z"))
                .Build()
                .Rule;

            (await rulesEngine.AddRuleAsync(expectedRule, RuleAddPriorityOption.AtNumber(1))).IsSuccess.Should().BeTrue();
            (await rulesEngine.AddRuleAsync(otherRule, RuleAddPriorityOption.AtNumber(2))).IsSuccess.Should().BeTrue();

            return rulesEngine;
        }

        private static void Tamper(Rule rule)
        {
            rule.Priority = 1000;
            rule.DateEnd = UtcDate("2020-01-01Z");
            rule.RootCondition?.Properties.Clear();
        }

        private static DateTime UtcDate(string date)
            => DateTime.Parse(date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
    }
}
