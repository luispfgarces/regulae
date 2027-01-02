namespace Regulae.WebUI.Tests.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Claims;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Microsoft.AspNetCore.Components.Authorization;
    using Microsoft.Extensions.Logging.Abstractions;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.Rql;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Services;
    using Xunit;

    public class WebUIAuthorizationContextTests
    {
        private const string Discounts = "Discounts";
        private const string Taxes = "Taxes";

        [Fact]
        public async Task GetInstancesAsync_GivenGrantOnOneInstance_ReturnsOnlyThatInstance()
        {
            // Arrange
            var context = await CreateContextAsync(
                User("ana", "pricing"),
                o => o.Grant(g => g.ToRole("pricing").OnInstances("Pricing").OnRulesets("*").Allow(WebUIActions.ReadOnly)));

            // Act
            var instances = await context.GetInstancesAsync();

            // Assert
            instances.Select(i => i.Name).Should().BeEquivalentTo("Pricing");
        }

        [Fact]
        public async Task GetInstanceAsync_GivenInstanceWithoutView_ReturnsNull()
        {
            // Arrange
            var context = await CreateContextAsync(
                User("ana", "pricing"),
                o => o.Grant(g => g.ToRole("pricing").OnInstances("Pricing").OnRulesets("*").Allow(WebUIActions.ReadOnly)));

            // Act
            var billing = await context.GetInstanceAsync(GuidGenerator.GenerateFromString("Billing"));

            // Assert
            billing.Should().BeNull("a stored instance id must not bypass the permission check");
        }

        [Fact]
        public async Task RulesEngine_GivenRulesetWithoutList_HidesRuleset()
        {
            // Arrange
            var instance = await GetPricingAsync(o => o.Grant(g => g.ToRole("pricing").OnInstances("*").OnRulesets(Discounts).Allow(WebUIActions.ReadOnly)));

            // Act
            var rulesets = await instance.RulesEngine.GetRulesetsAsync();

            // Assert
            rulesets.Keys.Should().BeEquivalentTo(Discounts);
        }

        [Fact]
        public async Task RulesEngine_GivenInstanceViewOnly_AllowsConditions()
        {
            // Arrange
            var instance = await GetPricingAsync(o => o.Grant(g => g.ToRole("pricing").OnInstances("*").Allow(WebUIActions.InstanceView)));

            // Act
            var conditions = await instance.RulesEngine.GetConditionsAsync();

            // Assert
            conditions.Should().NotBeNull("anyone who can open an instance can see its conditions");
        }

        [Fact]
        public async Task RulesEngine_GivenMissedMatchCheck_ThrowsUnauthorizedAccessException()
        {
            // Arrange
            var instance = await GetPricingAsync(o => o.Grant(g => g.ToRole("pricing").OnInstances("*").OnRulesets("*").Allow(WebUIActions.InstanceView | WebUIActions.RulesetsList)));

            // Act
            var act = () => instance.RulesEngine.MatchOneAsync(Discounts, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc), new Dictionary<string, object>(StringComparer.Ordinal));

            // Assert
            (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message.Should().Contain("match rules on ruleset 'Discounts'");
        }

        [Fact]
        public async Task RulesEngine_GivenUnfilteredSearch_RequiresReadAndFilteredSearchRequiresSearch()
        {
            // Arrange
            var instance = await GetPricingAsync(o => o.Grant(g => g.ToRole("pricing").OnInstances("*").OnRulesets("*").Allow(WebUIActions.InstanceView | WebUIActions.RulesSearch)));
            var unfiltered = new SearchArgs<string, string>(Discounts, DateTime.MinValue, DateTime.MaxValue);
            var filtered = new SearchArgs<string, string>(Discounts, DateTime.MinValue, DateTime.MaxValue)
            {
                Conditions = new Dictionary<string, object>(StringComparer.Ordinal) { { "IsVip", true } },
            };

            // Act
            var readAct = () => instance.RulesEngine.SearchAsync(unfiltered);
            var searchResult = await instance.RulesEngine.SearchAsync(filtered);

            // Assert
            await readAct.Should().ThrowAsync<UnauthorizedAccessException>();
            searchResult.Should().HaveCount(1);
        }

        [Fact]
        public async Task RulesEngine_GivenDeniedWrite_ReturnsFailedOperationResult()
        {
            // Arrange
            var instance = await GetPricingAsync(o => o.Grant(g => g.ToRole("pricing").OnInstances("*").OnRulesets("*").Allow(WebUIActions.ReadOnly)));

            // Act
            var result = await instance.RulesEngine.CreateRulesetAsync("NewRuleset");

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Errors.Should().ContainSingle().Which.Code.Should().Be(AuthorizingRulesEngine.AccessDeniedErrorCode);
        }

        [Theory]
        [InlineData(WebUIActions.RulesUpdate, false)]
        [InlineData(WebUIActions.RulesRead, false)]
        [InlineData(WebUIActions.RulesUpdate | WebUIActions.RulesRead, true)]
        public async Task RulesEngine_ReorderRules_RequiresUpdateAndRead(WebUIActions actions, bool isAllowed)
        {
            // Arrange
            var instance = await GetPricingAsync(o => o.Grant(g => g.ToRole("pricing").OnInstances("*").OnRulesets("*").Allow(WebUIActions.InstanceView | actions)));

            // Act
            var result = await instance.RulesEngine.ReorderRulesAsync(Discounts, [$"Vip rule for {Discounts}"]);

            // Assert
            result.IsSuccess.Should().Be(isAllowed);
            result.Errors.Select(e => e.Code).Should().Equal(isAllowed ? [] : [AuthorizingRulesEngine.AccessDeniedErrorCode]);
        }

        [Fact]
        public async Task CreateRqlEngine_GivenSearchDenied_ReportsRqlErrorAndHidesUnlistedRulesets()
        {
            // Arrange
            var instance = await GetPricingAsync(o => o
                .Grant(g => g.ToRole("pricing").OnInstances("*").OnRulesets(Discounts).Allow(WebUIActions.InstanceView | WebUIActions.RulesetsList | WebUIActions.RulesMatch | WebUIActions.RqlUse)));
            using var rqlEngine = instance.CreateRqlEngine();

            // Act
            var match = await rqlEngine.ExecuteAsync($"match one rule for \"{Discounts}\" on $2024-06-01Z$ when {{ @IsVip is true }};");
            var search = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync($"search rules for \"{Discounts}\" since $2024-01-01Z$ until $2024-12-31Z$ when {{ @IsVip is true }};"));
            var hidden = await Assert.ThrowsAsync<RqlException>(() => rqlEngine.ExecuteAsync($"match one rule for \"{Taxes}\" on $2024-06-01Z$ when {{ @IsVip is true }};"));

            // Assert
            match.Should().ContainSingle().Which.Should().BeOfType<RulesSetResult>().Which.NumberOfRules.Should().Be(1);
            search.Errors.Should().ContainSingle().Which.Text.Should().Contain("Access denied: you don't have permission to search rules on ruleset 'Discounts'");
            hidden.Errors.Should().ContainSingle().Which.Text.Should().Contain("was not found or you don't have permission to see it");
        }

        [Fact]
        public async Task GetInstancesAsync_GivenDefaultAllowAllProvider_ReturnsEveryInstanceWithFullAccess()
        {
            // Arrange
            var context = await CreateContextAsync(user: null, configure: null);

            // Act
            var instances = await context.GetInstancesAsync();
            var pricing = instances.Single(i => i.Name == "Pricing");

            // Assert
            instances.Should().HaveCount(2);
            (await pricing.IsAllowedAsync(WebUIActions.All, Taxes)).Should().BeTrue();
        }

        [Fact]
        public async Task GetInstanceAsync_ChangesNotAllowed_AllowsOnlyActionsThatChangeNothing()
        {
            // Arrange
            const WebUIActions changes = WebUIActions.RulesCreate | WebUIActions.RulesUpdate | WebUIActions.RulesActivate | WebUIActions.RulesImport
                | WebUIActions.RulesetsCreate | WebUIActions.ConditionsCreate | WebUIActions.InstanceAdmin;
            var context = await CreateContextAsync(user: null, configure: null, new WebUIOptions());
            var instance = await context.GetInstanceAsync(GuidGenerator.GenerateFromString("Pricing"));

            // Act
            var allowed = new List<WebUIActions>();
            foreach (var action in Enum.GetValues<WebUIActions>().Where(a => System.Numerics.BitOperations.IsPow2((int)a)))
            {
                if (await instance.IsAllowedAsync(action, Discounts))
                {
                    allowed.Add(action);
                }
            }

            var result = await instance.RulesEngine.CreateRulesetAsync("NewRuleset");

            // Assert
            allowed.Aggregate((a, b) => a | b).Should().Be(WebUIActions.All & ~changes);
            result.IsSuccess.Should().BeFalse();
        }

        private static async Task<WebUIAuthorizationContext> CreateContextAsync(
            ClaimsPrincipal user,
            Action<WebUIAuthorizationOptions> configure,
            WebUIOptions webUIOptions = null)
        {
            var instanceProvider = new RulesEngineInstanceProvider();
            var pricing = await CreateRulesEngineAsync();
            var billing = await CreateRulesEngineAsync();
            instanceProvider.AddInstance("Pricing", (_, _) => pricing);
            instanceProvider.AddInstance("Billing", (_, _) => billing);
            instanceProvider.EnumerateInstances(new EmptyServiceProvider());

            IWebUIPermissionProvider permissionProvider = AllowAllPermissionProvider.Instance;
            if (configure is not null)
            {
                var options = new WebUIAuthorizationOptions();
                configure(options);
                permissionProvider = new GrantsPermissionProvider(options);
            }

            var authenticationStateProvider = user is null ? null : new FixedAuthenticationStateProvider(user);
            return new WebUIAuthorizationContext(permissionProvider, instanceProvider, NullLoggerFactory.Instance, webUIOptions ?? new WebUIOptions { AllowChanges = true }, [], authenticationStateProvider!);
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();

            await rulesEngine.CreateConditionAsync("IsVip", DataTypes.Boolean);
            foreach (var ruleset in new[] { Discounts, Taxes })
            {
                await rulesEngine.CreateRulesetAsync(ruleset);
                var ruleResult = Rule.Create($"Vip rule for {ruleset}")
                    .InRuleset(ruleset)
                    .SetContent("vip")
                    .Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc))
                    .ApplyWhen("IsVip", Operators.Equal, true)
                    .Build();
                await rulesEngine.AddRuleAsync(ruleResult.Rule, RuleAddPriorityOption.AtSmallestNumber);
            }

            return rulesEngine;
        }

        private static async Task<AuthorizedRulesEngineInstance> GetPricingAsync(Action<WebUIAuthorizationOptions> configure)
        {
            var context = await CreateContextAsync(User("ana", "pricing"), configure);
            var instance = await context.GetInstanceAsync(GuidGenerator.GenerateFromString("Pricing"));
            instance.Should().NotBeNull();
            return instance;
        }

        private static ClaimsPrincipal User(string name, string role)
            => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.Role, role)], authenticationType: "Test"));

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class FixedAuthenticationStateProvider : AuthenticationStateProvider
        {
            private readonly AuthenticationState state;

            public FixedAuthenticationStateProvider(ClaimsPrincipal user)
            {
                this.state = new AuthenticationState(user);
            }

            public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(this.state);
        }
    }
}
