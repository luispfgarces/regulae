namespace Regulae.IntegrationTests.Features.RulesEngine.Caching
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Extensions;
    using Regulae.Providers.InMemory;
    using Xunit;

    public class CachedRulesTests
    {
        private const string Ruleset = "ruleset1";
        private static readonly Dictionary<string, object> noConditions = new(StringComparer.Ordinal);

        private readonly IRulesEngine rulesEngine;

        public CachedRulesTests()
        {
            this.rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Configure(c => c.UseInMemoryCache().SetAutoCreateRulesets(true))
                .Build();
        }

        [Fact]
        public async Task AddRule_RulesetAlreadyCached_NewRuleMatches()
        {
            // Arrange
            var matchDate = Utc(2026, 6, 1);
            await this.AddRuleAsync("old", Utc(2026, 1, 1));
            await this.MatchAsync(matchDate);

            // Act
            await this.AddRuleAsync("new", Utc(2026, 1, 1));

            // Assert
            (await this.MatchAsync(matchDate)).Should().Be("new");
        }

        [Fact]
        public async Task DeactivateRule_RulesetAlreadyCached_RuleNoLongerMatches()
        {
            // Arrange
            var matchDate = Utc(2026, 6, 1);
            var rule = await this.AddRuleAsync("rule", Utc(2026, 1, 1));
            (await this.MatchAsync(matchDate)).Should().Be("rule");

            // Act
            await this.rulesEngine.DeactivateRuleAsync(rule);

            // Assert
            (await this.MatchAsync(matchDate)).Should().BeNull();
        }

        [Theory]
        [InlineData(DateTimeKind.Utc)]
        [InlineData(DateTimeKind.Unspecified)]
        [InlineData(DateTimeKind.Local)]
        public async Task Match_RuleStartsAndEndsWithinADay_TimeOfDayIsRespected(DateTimeKind matchDateKind)
        {
            // Arrange
            await this.AddRuleAsync("rule", Utc(2026, 11, 1, 10), Utc(2026, 11, 1, 12));

            // Act
            var before = await this.MatchAsync(new DateTime(2026, 11, 1, 9, 0, 0, matchDateKind));
            var during = await this.MatchAsync(new DateTime(2026, 11, 1, 11, 0, 0, matchDateKind));
            var after = await this.MatchAsync(new DateTime(2026, 11, 1, 15, 0, 0, matchDateKind));

            // Assert
            before.Should().BeNull();
            during.Should().Be("rule");
            after.Should().BeNull();
        }

        [Fact]
        public async Task Match_DatesWithTheSameDigits_DoNotShareCachedRules()
        {
            // Arrange
            await this.AddRuleAsync("rule", Utc(2026, 11, 1));
            (await this.MatchAsync(Utc(2026, 11, 1))).Should().Be("rule");

            // Act
            var actual = await this.MatchAsync(Utc(2026, 1, 11));

            // Assert
            actual.Should().BeNull();
        }

        private static DateTime Utc(int year, int month, int day, int hour = 0) => new(year, month, day, hour, 0, 0, DateTimeKind.Utc);

        private async Task<Rule> AddRuleAsync(string name, DateTime dateBegin, DateTime? dateEnd = null)
        {
            var rule = Rule.Create(name)
                .InRuleset(Ruleset)
                .SetContent(name)
                .Since(dateBegin)
                .Until(dateEnd)
                .Build()
                .Rule;
            var result = await this.rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtSmallestNumber);
            result.IsSuccess.Should().BeTrue();
            return rule;
        }

        private async Task<string> MatchAsync(DateTime matchDate)
            => (await this.rulesEngine.MatchOneAsync(Ruleset, matchDate, noConditions))?.Name;
    }
}
