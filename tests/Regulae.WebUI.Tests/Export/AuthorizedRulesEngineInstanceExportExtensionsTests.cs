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

        private static AuthorizedRulesEngineInstance CreateInstance(IRulesEngine rulesEngine)
        {
            return new AuthorizedRulesEngineInstance(
                Guid.NewGuid(),
                "Sample",
                new AuthorizingRulesEngine(rulesEngine, "Sample", "ana", IsAllowedAsync, logger: null),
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
