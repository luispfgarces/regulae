namespace Regulae.WebUI.Tests.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Claims;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Microsoft.Extensions.Logging;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Changes;
    using Xunit;

    public class AuthorizingRulesEngineChangesTests
    {
        private const string Discounts = "Discounts";
        private static readonly ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ana")], "Test"));
        private readonly RecordingListener listener = new();
        private readonly RecordingLogger logger = new();

        [Fact]
        public async Task CreateRulesetAsync_Succeeds_ReportsWhoWhereAndWhen()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());
            var before = DateTime.UtcNow;

            var result = await sut.CreateRulesetAsync("Taxes");

            result.IsSuccess.Should().BeTrue();
            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.User.Should().BeSameAs(user);
            change.Instance.Should().Be("Pricing");
            change.Ruleset.Should().Be("Taxes");
            change.Action.Should().Be(WebUIActions.RulesetsCreate);
            change.Outcome.Should().Be(WebUIChangeOutcomes.Succeeded);
            change.Errors.Should().BeEmpty();
            change.Exception.Should().BeNull();
            change.OccurredAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(DateTime.UtcNow);
            change.OccurredAt.Kind.Should().Be(DateTimeKind.Utc);
        }

        [Fact]
        public async Task CreateRulesetAsync_RejectedByEngine_ReportsErrors()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());

            var result = await sut.CreateRulesetAsync(Discounts);

            result.IsSuccess.Should().BeFalse();
            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Outcome.Should().Be(WebUIChangeOutcomes.Failed);
            change.Errors.Should().BeEquivalentTo(result.Errors);
        }

        [Fact]
        public async Task CreateRulesetAsync_EngineThrows_ReportsExceptionAndRethrows()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());

            var act = () => sut.CreateRulesetAsync(" ");

            var exception = (await act.Should().ThrowAsync<ArgumentNullException>()).Which;
            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Outcome.Should().Be(WebUIChangeOutcomes.Error);
            change.Exception.Should().BeSameAs(exception);
        }

        [Fact]
        public async Task CreateRulesetAsync_Denied_ReportsDeniedAndChangesNothing()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var sut = this.CreateSut(rulesEngine, allowed: WebUIActions.ReadOnly);

            var result = await sut.CreateRulesetAsync("Taxes");

            result.Errors.Should().ContainSingle().Which.Code.Should().Be(AuthorizingRulesEngine.AccessDeniedErrorCode);
            this.listener.Changes.Should().ContainSingle().Which.Outcome.Should().Be(WebUIChangeOutcomes.Denied);
            (await rulesEngine.GetRulesetsAsync()).Should().NotContainKey("Taxes");
        }

        [Fact]
        public async Task CreateRulesetAsync_ChangesNotAllowed_IsDeniedEvenWithPermission()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var sut = this.CreateSut(rulesEngine, allowChanges: false);

            var result = await sut.CreateRulesetAsync("Taxes");

            result.Errors.Should().ContainSingle().Which.Code.Should().Be(AuthorizingRulesEngine.ChangesNotAllowedErrorCode);
            this.listener.Changes.Should().ContainSingle().Which.Outcome.Should().Be(WebUIChangeOutcomes.Denied);
            (await rulesEngine.GetRulesetsAsync()).Should().NotContainKey("Taxes");
        }

        [Fact]
        public async Task CreateConditionAsync_Succeeds_ReportsCondition()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());

            await sut.CreateConditionAsync("Country", DataTypes.String);

            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Action.Should().Be(WebUIActions.ConditionsCreate);
            change.Ruleset.Should().BeNull();
            change.Before.Should().BeNull();
            change.After.Condition.Name.Should().Be("Country");
            change.After.Condition.DataType.Should().Be(DataTypes.String);
        }

        [Fact]
        public async Task AddRuleAsync_Succeeds_ReportsRuleWithItsPriority()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());

            await sut.AddRuleAsync(CreateRule("C"), RuleAddPriorityOption.AtLargestNumber);

            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Action.Should().Be(WebUIActions.RulesCreate);
            change.Ruleset.Should().Be(Discounts);
            change.Before.Should().BeNull();
            change.After.Rule.Name.Should().Be("C");
            change.After.Rule.Priority.Should().Be(3);
        }

        [Fact]
        public async Task UpdateRuleAsync_Succeeds_ReportsRuleBeforeAndAfter()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());
            var rule = CreateRule("A");
            rule.Priority = 2;

            await sut.UpdateRuleAsync(rule);

            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Action.Should().Be(WebUIActions.RulesUpdate);
            change.Before.Rule.Priority.Should().Be(1);
            change.After.Rule.Priority.Should().Be(2);
        }

        [Fact]
        public async Task UpdateRuleAsync_Fails_ReportsAttemptedRule()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());
            var rule = CreateRule("A");
            rule.Priority = 1;
            rule.DateEnd = rule.DateBegin.AddDays(-1);

            var result = await sut.UpdateRuleAsync(rule);

            result.IsSuccess.Should().BeFalse();
            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Outcome.Should().Be(WebUIChangeOutcomes.Failed);
            change.Before.Rule.DateEnd.Should().BeNull();
            change.After.Rule.DateEnd.Should().Be(rule.DateEnd);
        }

        [Theory]
        [InlineData(WebUIActions.All, WebUIChangeOutcomes.Succeeded)]
        [InlineData(WebUIActions.ReadOnly, WebUIChangeOutcomes.Denied)]
        public async Task DeactivateRuleAsync_ReportsActiveBeforeAndAfter(WebUIActions allowed, WebUIChangeOutcomes outcome)
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync(), allowed);
            var rule = CreateRule("A");
            rule.Priority = 1;

            await sut.DeactivateRuleAsync(rule);

            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Action.Should().Be(WebUIActions.RulesActivate);
            change.Outcome.Should().Be(outcome);
            change.Before.Rule.Active.Should().BeTrue();
            change.After.Rule.Active.Should().BeFalse();
        }

        [Theory]
        [InlineData(WebUIActions.RulesUpdate, true, 2, true)]
        [InlineData(WebUIActions.RulesUpdate, false, 1, false)]
        [InlineData(WebUIActions.RulesActivate, false, 2, false)]
        [InlineData(WebUIActions.RulesUpdate | WebUIActions.RulesActivate, false, 2, true)]
        public async Task UpdateRuleAsync_RequiresActivatePermissionToChangeActive(WebUIActions allowed, bool active, int priority, bool isAllowed)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var sut = this.CreateSut(rulesEngine, allowed, listeners: []);
            var rule = CreateRule("A", active);
            rule.Priority = priority;

            var result = await sut.UpdateRuleAsync(rule);

            result.IsSuccess.Should().Be(isAllowed);
            (await GetRuleAsync(rulesEngine, "A")).Priority.Should().Be(isAllowed ? priority : 1);
        }

        [Theory]
        [InlineData(1, null, true)]
        [InlineData(2, null, false)]
        [InlineData(1, "2030-01-01Z", false)]
        public async Task DeactivateRuleAsync_RequiresUpdatePermissionToChangeAnythingElse(int priority, string dateEnd, bool isAllowed)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var sut = this.CreateSut(rulesEngine, WebUIActions.RulesActivate, listeners: []);
            var rule = CreateRule("A");
            rule.Priority = priority;
            rule.DateEnd = dateEnd is null ? null : DateTime.Parse(dateEnd);

            var result = await sut.DeactivateRuleAsync(rule);

            result.IsSuccess.Should().Be(isAllowed);
            var storedRule = await GetRuleAsync(rulesEngine, "A");
            storedRule.Active.Should().Be(!isAllowed);
            storedRule.Priority.Should().Be(1);
            storedRule.DateEnd.Should().BeNull();
        }

        [Fact]
        public async Task ReorderRulesAsync_Succeeds_ReportsNamesInOldAndNewOrder()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync());

            await sut.ReorderRulesAsync(Discounts, ["B", "A"]);

            var change = this.listener.Changes.Should().ContainSingle().Subject;
            change.Action.Should().Be(WebUIActions.RulesUpdate);
            change.Before.RuleNames.Should().Equal("A", "B");
            change.After.RuleNames.Should().Equal("B", "A");
        }

        [Fact]
        public async Task Change_ListenerThrows_LogsErrorCallsOthersAndReturnsResult()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync(), listeners: [new ThrowingListener(), this.listener]);

            var result = await sut.CreateRulesetAsync("Taxes");

            result.IsSuccess.Should().BeTrue();
            this.listener.Changes.Should().ContainSingle();
            this.logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException);
        }

        [Fact]
        public async Task Change_WithoutListeners_IsLogged()
        {
            var sut = this.CreateSut(await CreateRulesEngineAsync(), listeners: []);

            await sut.AddRuleAsync(CreateRule("C"), RuleAddPriorityOption.AtLargestNumber);

            this.logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Information)
                .Which.Message.Should().ContainAll("ana", nameof(WebUIActions.RulesCreate), "Pricing", Discounts, "'C'");
        }

        private static Rule CreateRule(string name, bool active = true) => Rule.Create(name)
            .InRuleset(Discounts)
            .SetContent(name)
            .Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc))
            .WithActive(active)
            .Build()
            .Rule;

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            await rulesEngine.CreateRulesetAsync(Discounts);
            await rulesEngine.AddRuleAsync(CreateRule("A"), RuleAddPriorityOption.AtLargestNumber);
            await rulesEngine.AddRuleAsync(CreateRule("B"), RuleAddPriorityOption.AtLargestNumber);
            return rulesEngine;
        }

        private static async Task<Rule> GetRuleAsync(IRulesEngine rulesEngine, string name)
            => (await rulesEngine.SearchAsync(new SearchArgs<string, string>(Discounts, DateTime.MinValue, DateTime.MaxValue))).Single(r => r.Name == name);

        private AuthorizingRulesEngine CreateSut(
            IRulesEngine rulesEngine,
            WebUIActions allowed = WebUIActions.All,
            bool allowChanges = true,
            IWebUIChangeListener[] listeners = null)
            => new(
                rulesEngine,
                "Pricing",
                user,
                (actions, _) => new ValueTask<bool>((allowed & actions) == actions),
                this.logger,
                listeners ?? [this.listener],
                allowChanges);

        private sealed class RecordingListener : IWebUIChangeListener
        {
            public List<WebUIChangeContext> Changes { get; } = [];

            public ValueTask OnChangeAsync(WebUIChangeContext context)
            {
                this.Changes.Add(context);
                return ValueTask.CompletedTask;
            }
        }

        private sealed class RecordingLogger : ILogger
        {
            public List<(LogLevel Level, string Message, Exception Exception)> Entries { get; } = [];

            public IDisposable BeginScope<TState>(TState state) => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
                => this.Entries.Add((logLevel, formatter(state, exception), exception));
        }

        private sealed class ThrowingListener : IWebUIChangeListener
        {
            public ValueTask OnChangeAsync(WebUIChangeContext context) => throw new InvalidOperationException("audit store is down");
        }
    }
}
