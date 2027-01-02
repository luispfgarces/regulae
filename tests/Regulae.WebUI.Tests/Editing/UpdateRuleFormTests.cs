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

    public class UpdateRuleFormTests
    {
        private const WebUIActions FullAccess = WebUIActions.RulesRead | WebUIActions.RulesUpdate | WebUIActions.RulesActivate;
        private const string Sales = "Sales";

        [Fact]
        public async Task LoadAsync_ExistentRule_FillsFormWithStoredValues()
        {
            var rulesEngine = await CreateRulesEngineAsync();

            var form = await LoadAsync(rulesEngine, "B");

            form.Rule.Name.Should().Be("B");
            form.Active.Should().BeTrue();
            form.Priority.Should().Be(2);
            form.LargestPriority.Should().Be(3);
            form.HasNoDateEnd.Should().BeTrue();
            form.DateEnd.Should().BeNull();
            form.HasChanges.Should().BeFalse();
        }

        [Theory]
        [InlineData("Missing", FullAccess)]
        [InlineData("B", WebUIActions.RulesUpdate)]
        public async Task LoadAsync_RuleMissingOrNotReadable_ReturnsNull(string name, WebUIActions allowed)
        {
            var form = await LoadAsync(await CreateRulesEngineAsync(), name, allowed);

            form.Should().BeNull();
        }

        [Fact]
        public async Task SaveAsync_AllFieldsChanged_SavesThem()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await LoadAsync(rulesEngine, "B");
            form.Active = false;
            form.Priority = 1;
            form.HasNoDateEnd = false;
            form.DateEnd = new DateTime(2030, 1, 2, 3, 4, 5);

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeTrue();
            form.Errors.Should().BeEmpty();
            var rule = await GetRuleAsync(rulesEngine, "B");
            rule.Active.Should().BeFalse();
            rule.Priority.Should().Be(1);
            rule.DateEnd.Should().Be(new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            rule.DateEnd.Value.Kind.Should().Be(DateTimeKind.Utc);
        }

        [Fact]
        public async Task SaveAsync_RuleMovedSinceLoaded_KeepsItsNewPriority()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await LoadAsync(rulesEngine, "B");
            await rulesEngine.ReorderRulesAsync(Sales, ["B", "A", "C"]);
            form.Active = false;

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeTrue();
            var rule = await GetRuleAsync(rulesEngine, "B");
            rule.Active.Should().BeFalse();
            rule.Priority.Should().Be(1);
        }

        [Fact]
        public async Task SaveAsync_DateEndRemoved_RuleNeverEnds()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var ended = await GetRuleAsync(rulesEngine, "B");
            ended.DateEnd = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(5);
            await rulesEngine.UpdateRuleAsync(ended);
            var form = await LoadAsync(rulesEngine, "B");
            var hadChanges = form.HasChanges;
            form.HasNoDateEnd = true;

            var isSaved = await form.SaveAsync();

            hadChanges.Should().BeFalse();
            isSaved.Should().BeTrue();
            (await GetRuleAsync(rulesEngine, "B")).DateEnd.Should().BeNull();
        }

        [Theory]
        [InlineData(null, "Enter a priority between 1 and 3.")]
        [InlineData(0, "Enter a priority between 1 and 3.")]
        [InlineData(4, "Enter a priority between 1 and 3.")]
        public async Task SaveAsync_InvalidPriority_ShowsError(int? priority, string error)
        {
            var form = await LoadAsync(await CreateRulesEngineAsync(), "B");
            form.Priority = priority;

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeFalse();
            form.Errors.Should().Equal(error);
        }

        [Fact]
        public async Task SaveAsync_DateEndEmpty_ShowsErrorInsteadOfRemovingIt()
        {
            var form = await LoadAsync(await CreateRulesEngineAsync(), "B");
            form.HasNoDateEnd = false;

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeFalse();
            form.Errors.Should().ContainSingle().Which.Should().Contain("No end date");
        }

        [Fact]
        public async Task SaveAsync_DateEndBeforeDateBegin_ShowsEngineErrorAndKeepsInput()
        {
            var form = await LoadAsync(await CreateRulesEngineAsync(), "B");
            form.HasNoDateEnd = false;
            form.DateEnd = new DateTime(2000, 1, 1);

            var isSaved = await form.SaveAsync();

            isSaved.Should().BeFalse();
            form.Errors.Should().ContainSingle();
            form.DateEnd.Should().Be(new DateTime(2000, 1, 1));
        }

        [Fact]
        public async Task SaveAsync_OnlyActivatePermission_ChangesOnlyActive()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await LoadAsync(rulesEngine, "B", WebUIActions.RulesRead | WebUIActions.RulesActivate);
            form.Active = false;

            var isSaved = await form.SaveAsync();

            form.CanUpdate.Should().BeFalse();
            form.CanActivate.Should().BeTrue();
            isSaved.Should().BeTrue();
            (await GetRuleAsync(rulesEngine, "B")).Active.Should().BeFalse();
        }

        [Theory]
        [InlineData(FullAccess, true)]
        [InlineData(WebUIActions.RulesRead | WebUIActions.RulesActivate, true)]
        [InlineData(WebUIActions.RulesRead | WebUIActions.RulesUpdate, true)]
        [InlineData(WebUIActions.RulesRead, false)]
        [InlineData(WebUIActions.RulesUpdate | WebUIActions.RulesActivate, false)]
        public async Task CanOpenAsync_RequiresReadAndOneOfTheChanges(WebUIActions allowed, bool expected)
        {
            var instance = CreateInstance(await CreateRulesEngineAsync(), allowed);

            (await UpdateRuleForm.CanOpenAsync(instance, Sales)).Should().Be(expected);
        }

        private static AuthorizedRulesEngineInstance CreateInstance(IRulesEngine rulesEngine, WebUIActions allowed)
        {
            return new AuthorizedRulesEngineInstance(
                Guid.NewGuid(),
                "Sample",
                new AuthorizingRulesEngine(rulesEngine, "Sample", new ClaimsPrincipal(), IsAllowedAsync, logger: null, listeners: [], allowChanges: true),
                IsAllowedAsync);

            ValueTask<bool> IsAllowedAsync(WebUIActions actions, string ruleset) => new((allowed & actions) == actions);
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            await rulesEngine.CreateRulesetAsync(Sales);
            foreach (var name in new[] { "A", "B", "C" })
            {
                var rule = Rule.Create(name).InRuleset(Sales).SetContent(name).Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Build().Rule;
                await rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtLargestNumber);
            }

            return rulesEngine;
        }

        private static async Task<Rule> GetRuleAsync(IRulesEngine rulesEngine, string name)
            => (await rulesEngine.SearchAsync(new SearchArgs<string, string>(Sales, DateTime.MinValue, DateTime.MaxValue))).Single(r => r.Name == name);

        private static Task<UpdateRuleForm> LoadAsync(IRulesEngine rulesEngine, string name, WebUIActions allowed = FullAccess)
            => UpdateRuleForm.LoadAsync(CreateInstance(rulesEngine, allowed), Sales, name);
    }
}
