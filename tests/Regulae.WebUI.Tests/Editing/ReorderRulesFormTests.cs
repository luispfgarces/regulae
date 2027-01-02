namespace Regulae.WebUI.Tests.Editing
{
    using System;
    using System.Linq;
    using System.Security.Claims;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Editing;
    using Regulae.WebUI.Services;
    using Xunit;

    public class ReorderRulesFormTests
    {
        private const WebUIActions FullAccess = WebUIActions.RulesRead | WebUIActions.RulesUpdate;
        private const string Sales = "Sales";

        [Fact]
        public async Task LoadAsync_ListsAllRulesByPriorityIncludingInactive()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            await rulesEngine.DeactivateRuleAsync((await SearchAsync(rulesEngine)).Single(r => r.Name == "B"));

            var form = await LoadAsync(rulesEngine);

            form.Items.Select(i => (i.Name, i.Active, i.OriginalPriority)).Should().Equal(("A", true, 1), ("B", false, 2), ("C", true, 3), ("D", true, 4));
            form.HasChanges.Should().BeFalse();
        }

        [Theory]
        [InlineData(WebUIActions.RulesRead)]
        [InlineData(WebUIActions.RulesUpdate)]
        public async Task LoadAsync_PermissionMissing_ReturnsNull(WebUIActions allowed)
            => (await LoadAsync(await CreateRulesEngineAsync(), allowed)).Should().BeNull();

        [Theory]
        [InlineData("A", 3, "B,C,A,D")]
        [InlineData("D", 1, "D,A,B,C")]
        [InlineData("B", 99, "A,C,D,B")]
        [InlineData("B", -5, "B,A,C,D")]
        [InlineData("B", 2, "A,B,C,D")]
        public async Task MoveTo_Position_MovesRuleWithinTheList(string name, int position, string expected)
        {
            var form = await LoadAsync(await CreateRulesEngineAsync());

            form.MoveTo(form.Items.Single(i => i.Name == name), position);

            string.Join(',', form.Items.Select(i => i.Name)).Should().Be(expected);
            form.HasChanges.Should().Be(expected != "A,B,C,D");
        }

        [Fact]
        public async Task SaveAsync_NewOrder_ChangesPriorities()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await LoadAsync(rulesEngine);
            form.MoveTo(form.Items[3], 1);

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeTrue();
            form.Errors.Should().BeEmpty();
            (await GetNamesAsync(rulesEngine)).Should().Equal("D", "A", "B", "C");
        }

        [Fact]
        public async Task SaveAsync_RuleAddedMeanwhile_AsksToReloadAndSavesNothing()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await LoadAsync(rulesEngine);
            form.MoveTo(form.Items[3], 1);
            await AddRuleAsync(rulesEngine, "E");

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeFalse();
            form.MustReload.Should().BeTrue();
            form.Errors.Should().ContainSingle();
            form.Items.Select(i => i.Name).Should().Equal("D", "A", "B", "C");
            (await GetNamesAsync(rulesEngine)).Should().Equal("A", "B", "C", "D", "E");
        }

        [Fact]
        public async Task SaveAsync_RulesReorderedMeanwhile_AsksToReloadAndSavesNothing()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await LoadAsync(rulesEngine);
            form.MoveTo(form.Items[3], 1);
            await rulesEngine.ReorderRulesAsync(Sales, ["B", "A", "C", "D"]);

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeFalse();
            form.MustReload.Should().BeTrue();
            (await GetNamesAsync(rulesEngine)).Should().Equal("B", "A", "C", "D");
        }

        [Fact]
        public async Task SaveAsync_NoChanges_ShowsError()
        {
            var form = await LoadAsync(await CreateRulesEngineAsync());

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeFalse();
            form.MustReload.Should().BeFalse();
            form.Errors.Should().Equal("There are no changes to save.");
        }

        private static async Task AddRuleAsync(IRulesEngine rulesEngine, string name)
        {
            var rule = Rule.Create(name).InRuleset(Sales).SetContent(name).Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Build().Rule;
            await rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtLargestNumber);
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            await rulesEngine.CreateRulesetAsync(Sales);
            foreach (var name in new[] { "A", "B", "C", "D" })
            {
                await AddRuleAsync(rulesEngine, name);
            }

            return rulesEngine;
        }

        private static async Task<string[]> GetNamesAsync(IRulesEngine rulesEngine)
            => (await SearchAsync(rulesEngine)).OrderBy(r => r.Priority).Select(r => r.Name).ToArray();

        private static Task<ReorderRulesForm> LoadAsync(IRulesEngine rulesEngine, WebUIActions allowed = FullAccess)
        {
            var instance = new AuthorizedRulesEngineInstance(
                Guid.NewGuid(),
                "Sample",
                new AuthorizingRulesEngine(rulesEngine, "Sample", new ClaimsPrincipal(), IsAllowedAsync, logger: null, listeners: [], allowChanges: true),
                IsAllowedAsync);
            return ReorderRulesForm.LoadAsync(instance, Sales);

            ValueTask<bool> IsAllowedAsync(WebUIActions actions, string ruleset) => new((allowed & actions) == actions);
        }

        private static async Task<Rule[]> SearchAsync(IRulesEngine rulesEngine)
            => (await rulesEngine.SearchAsync(new SearchArgs<string, string>(Sales, DateTime.MinValue, DateTime.MaxValue))).ToArray();
    }
}
