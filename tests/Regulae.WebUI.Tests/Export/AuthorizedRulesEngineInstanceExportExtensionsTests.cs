namespace Regulae.WebUI.Tests.Export
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Export;
    using Regulae.WebUI.Services;
    using Regulae.WebUI.ViewModels;
    using Xunit;

    public class AuthorizedRulesEngineInstanceExportExtensionsTests
    {
        private static readonly string[] rulesets = ["Full", "ReadOnly", "ExportOnly"];

        [Fact]
        public async Task ExportRulesetsAsync_GivenRulesetsWithoutReadOrExport_LeavesThemOut()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            var instance = CreateInstance(rulesEngine);

            // Act
            var document = await instance.ExportRulesetsAsync(rulesets, excludeInactiveRules: false);

            // Assert
            document.Scope.Should().Be(ExportScopes.Rulesets);
            document.Instance.Name.Should().Be("Sample");
            document.Rulesets.Select(r => r.Name).Should().Equal("Full");
        }

        [Fact]
        public async Task ExportSearchAsync_GivenRulesetWithoutExport_LeavesItOut()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            var instance = CreateInstance(rulesEngine);
            var found = new[] { "Full", "ReadOnly", "ExportOnly" }
                .Select(r => new RuleViewModel { Name = "Rule", Ruleset = r })
                .ToList();

            // Act
            var document = await instance.ExportSearchAsync(found);

            // Assert
            document.Rulesets.Select(r => r.Name).Should().Equal("ExportOnly", "Full");
        }

        [Fact]
        public async Task GetExportRulesetOptionsAsync_GivenRulesetsWithoutReadOrExport_ReturnsThemAsNotExportable()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            foreach (var (name, active) in new[] { ("First", true), ("Second", true), ("Third", false) })
            {
                var ruleResult = Rule.Create(name).InRuleset("Full").SetContent("content").Since(DateTime.UnixEpoch).WithActive(active).Build();
                await rulesEngine.AddRuleAsync(ruleResult.Rule, RuleAddPriorityOption.AtLargestNumber);
            }

            var instance = CreateInstance(rulesEngine);

            // Act
            var options = await instance.GetExportRulesetOptionsAsync();

            // Assert
            options.Select(o => (o.Name, o.CanExport, o.ActiveRulesCount, o.InactiveRulesCount)).Should().Equal(
                ("ExportOnly", false, 0, 0),
                ("Full", true, 2, 1),
                ("ReadOnly", false, 0, 0));
        }

        [Theory]
        [InlineData("Full", true)]
        [InlineData("ReadOnly", false)]
        public async Task CanExportAnyRulesetAsync_GivenRuleset_ReturnsIfItCanBeExported(string ruleset, bool expected)
        {
            // Arrange
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();
            await rulesEngine.CreateRulesetAsync(ruleset);
            var instance = CreateInstance(rulesEngine);

            // Act
            var actual = await instance.CanExportAnyRulesetAsync();

            // Assert
            actual.Should().Be(expected);
        }

        private static AuthorizedRulesEngineInstance CreateInstance(IRulesEngine rulesEngine)
        {
            return new AuthorizedRulesEngineInstance(
                Guid.NewGuid(),
                "Sample",
                new AuthorizingRulesEngine(rulesEngine, "Sample", new System.Security.Claims.ClaimsPrincipal(), IsAllowedAsync, logger: null, listeners: [], allowChanges: false),
                IsAllowedAsync);

            static ValueTask<bool> IsAllowedAsync(WebUIActions action, string ruleset) => new ValueTask<bool>(action switch
            {
                WebUIActions.RulesRead => ruleset is "Full" or "ReadOnly",
                WebUIActions.RulesExport => ruleset is "Full" or "ExportOnly",
                _ => true,
            });
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();
            foreach (var ruleset in rulesets)
            {
                await rulesEngine.CreateRulesetAsync(ruleset);
            }

            return rulesEngine;
        }
    }
}
