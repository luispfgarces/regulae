namespace Regulae.Rql.IntegrationTests.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.Rql;
    using Xunit;

    public class RqlAuthorizationTests
    {
        private const string HiddenRuleset = "RulesHidden";
        private const string MatchOnlyRuleset = "RulesMatchOnly";
        private const string OpenRuleset = "RulesOpen";

        [Fact]
        public async Task ExecuteAsync_GivenAuthorizedMatchAndSearch_ReturnsRules()
        {
            // Arrange
            using var rqlEngine = await CreateRqlEngineAsync(new StubAuthorizer());

            // Act
            var matchResults = await rqlEngine.ExecuteAsync($"match one rule for \"{OpenRuleset}\" on $2024-06-01Z$ when {{ @IsVip is true }};");
            var searchResults = await rqlEngine.ExecuteAsync($"search rules for \"{OpenRuleset}\" since $2024-01-01Z$ until $2024-12-31Z$ when {{ @IsVip is true }};");

            // Assert
            matchResults.Should().ContainSingle().Which.Should().BeOfType<RulesSetResult>().Which.NumberOfRules.Should().Be(1);
            searchResults.Should().ContainSingle().Which.Should().BeOfType<RulesSetResult>().Which.NumberOfRules.Should().Be(1);
        }

        [Fact]
        public async Task ExecuteAsync_GivenHiddenRuleset_FailsWithSameErrorAsUnknownRuleset()
        {
            // Arrange
            using var rqlEngine = await CreateRqlEngineAsync(new StubAuthorizer());

            // Act
            var hidden = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync($"match one rule for \"{HiddenRuleset}\" on $2024-06-01Z$ when {{ @IsVip is true }};"));
            var unknown = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync("match one rule for \"DoesNotExist\" on $2024-06-01Z$ when { @IsVip is true };"));

            // Assert
            hidden.Errors.Should().ContainSingle().Which.Text.Should().Contain($"The ruleset '{HiddenRuleset}' was not found or you don't have permission to see it");
            unknown.Errors.Should().ContainSingle().Which.Text.Should().Contain("The ruleset 'DoesNotExist' was not found or you don't have permission to see it");
        }

        [Fact]
        public async Task ExecuteAsync_GivenListedRulesetWithoutSearchPermission_FailsWithAccessDenied()
        {
            // Arrange
            using var rqlEngine = await CreateRqlEngineAsync(new StubAuthorizer());

            // Act
            var actual = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync($"search rules for \"{MatchOnlyRuleset}\" since $2024-01-01Z$ until $2024-12-31Z$ when {{ @IsVip is true }};"));

            // Assert
            actual.Errors.Should().ContainSingle().Which.Text.Should().Contain($"Access denied: you don't have permission to search rules on ruleset '{MatchOnlyRuleset}'");
        }

        [Fact]
        public async Task ExecuteAsync_GivenDeniedStatementFollowedByAllowedOne_StopsAtDeniedStatementLikeAnyOtherError()
        {
            // Arrange
            using var rqlEngine = await CreateRqlEngineAsync(new StubAuthorizer());
            var rql = $"search rules for \"{MatchOnlyRuleset}\" since $2024-01-01Z$ until $2024-12-31Z$ when {{ @IsVip is true }};" +
                $" match one rule for \"{MatchOnlyRuleset}\" on $2024-06-01Z$ when {{ @IsVip is true }};";

            // Act
            var actual = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync(rql));

            // Assert
            actual.Errors.Should().ContainSingle().Which.Text.Should().Contain("Access denied");
        }

        [Fact]
        public async Task ExecuteAsync_GivenNoAuthorizer_KeepsOriginalNotFoundMessage()
        {
            // Arrange
            using var rqlEngine = await CreateRqlEngineAsync(authorizer: null);

            // Act
            var actual = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync("match one rule for \"DoesNotExist\" on $2024-06-01Z$ when { @IsVip is true };"));

            // Assert
            actual.Errors.Should().ContainSingle().Which.Text.Should().Contain("The ruleset 'DoesNotExist' was not found")
                .And.NotContain("permission");
        }

        [Fact]
        public async Task ExecuteAsync_GivenRulesEngineDenyingCallThatWasNotChecked_ReportsRqlErrorInsteadOfThrowing()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            using var rqlEngine = new DenyingRulesEngine(rulesEngine).GetRqlEngine(new RqlOptions());

            // Act
            var actual = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync($"match one rule for \"{OpenRuleset}\" on $2024-06-01Z$ when {{ @IsVip is true }};"));

            // Assert
            actual.Errors.Should().ContainSingle().Which.Text.Should().Contain("Access denied: denied by test");
        }

        [Fact]
        public async Task ProvideAssistSuggestionsAsync_GivenAuthorizer_SuggestsOnlyListedRulesets()
        {
            // Arrange
            using var rqlEngine = await CreateRqlEngineAsync(new StubAuthorizer());
            var rql = "match one rule for R";

            // Act
            var actual = await rqlEngine.ProvideAssistSuggestionsAsync(rql, RqlSourcePosition.From(1, (uint)rql.Length));

            // Assert
            actual.Select(s => s.Lexeme).Should().BeEquivalentTo($"\"{MatchOnlyRuleset}\"", $"\"{OpenRuleset}\"");
        }

        [Fact]
        public async Task ProvideAssistSuggestionsAsync_GivenRulesetWithoutConditionsPermission_SuggestsNoConditions()
        {
            // Arrange
            var authorizer = new StubAuthorizer();
            authorizer.Denied.Add((RulesEngineOperations.ReadUniqueConditions, OpenRuleset));
            using var rqlEngine = await CreateRqlEngineAsync(authorizer);
            using var openRqlEngine = await CreateRqlEngineAsync(new StubAuthorizer());
            var rql = $"match one rule for \"{OpenRuleset}\" on $2024-06-01Z$ when {{ @";
            var position = RqlSourcePosition.From(1, (uint)rql.Length);

            // Act
            var denied = await rqlEngine.ProvideAssistSuggestionsAsync(rql, position);
            var allowed = await openRqlEngine.ProvideAssistSuggestionsAsync(rql, position);

            // Assert
            allowed.Should().NotBeEmpty();
            denied.Should().BeEmpty();
        }

        private static async Task<IRqlEngine> CreateRqlEngineAsync(IRulesEngineAuthorizer? authorizer)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            return rulesEngine.GetRqlEngine(new RqlOptions { Authorizer = authorizer! });
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();

            await rulesEngine.CreateConditionAsync("IsVip", DataTypes.Boolean);
            foreach (var ruleset in new[] { HiddenRuleset, MatchOnlyRuleset, OpenRuleset })
            {
                await rulesEngine.CreateRulesetAsync(ruleset);
                var ruleResult = Rule.Create($"Vip rule for {ruleset}")
                    .InRuleset(ruleset)
                    .SetContent("vip")
                    .Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc))
                    .ApplyWhen("IsVip", Operators.Equal, true)
                    .Build();
                ruleResult.IsSuccess.Should().BeTrue(string.Join(", ", ruleResult.Errors));
                var operationResult = await rulesEngine.AddRuleAsync(ruleResult.Rule, RuleAddPriorityOption.AtSmallestNumber);
                operationResult.IsSuccess.Should().BeTrue(string.Join(", ", operationResult.Errors));
            }

            return rulesEngine;
        }

        private sealed class StubAuthorizer : IRulesEngineAuthorizer
        {
            public HashSet<(RulesEngineOperations, string)> Denied { get; } = new()
            {
                (RulesEngineOperations.ListRulesets, HiddenRuleset),
                (RulesEngineOperations.MatchRules, HiddenRuleset),
                (RulesEngineOperations.SearchRules, HiddenRuleset),
                (RulesEngineOperations.ReadUniqueConditions, HiddenRuleset),
                (RulesEngineOperations.SearchRules, MatchOnlyRuleset),
            };

            public ValueTask<bool> IsAuthorizedAsync(RulesEngineAuthorizationContext context)
                => new(!this.Denied.Contains((context.Operation, context.Ruleset)));
        }
    }
}
