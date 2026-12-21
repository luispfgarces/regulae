namespace Regulae.WebUI.Tests.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Claims;
    using System.Text;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Microsoft.Extensions.Configuration;
    using Regulae.WebUI.Authorization;
    using Xunit;

    public class GrantsPermissionProviderTests
    {
        private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

        [Fact]
        public async Task GetAllowedActionsAsync_GivenRoleGrant_AllowsOnlyUsersInRole()
        {
            // Arrange
            var provider = CreateProvider(o => o.Grant(g => g.ToRole("rules-admin").OnInstances("*").OnRulesets("*").AllowAll()));

            // Act
            var admin = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(User("alice", roles: ["rules-admin"]), "Pricing", "Discounts"));
            var other = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(User("bob"), "Pricing", "Discounts"));

            // Assert
            admin.Should().Be(WebUIActions.All);
            other.Should().Be(WebUIActions.None);
        }

        [Fact]
        public async Task GetAllowedActionsAsync_GivenClaimGrantWithWildcards_AllowsMatchingRulesetsOnly()
        {
            // Arrange
            var provider = CreateProvider(o => o.Grant(g => g.ToClaim("groups", "pricing").OnInstances("Pricing").OnRulesets("Discount*").Allow(WebUIActions.ReadOnly | WebUIActions.RulesExport)));
            var user = User("carol", claims: [new Claim("groups", "pricing")]);

            // Act
            var discounts = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(user, "Pricing", "DiscountsEurope"));
            var taxes = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(user, "Pricing", "Taxes"));
            var otherInstance = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(user, "Billing", "DiscountsEurope"));

            // Assert
            discounts.Should().Be(WebUIActions.ReadOnly | WebUIActions.RulesExport);
            taxes.Should().Be(WebUIActions.InstanceView | WebUIActions.RqlUse, "instance scoped actions ignore the rulesets list");
            otherInstance.Should().Be(WebUIActions.None);
        }

        [Fact]
        public async Task GetAllowedActionsAsync_GivenNoRuleset_ReturnsOnlyInstanceScopedActions()
        {
            // Arrange
            var provider = CreateProvider(o => o.Grant(g => g.ToAuthenticatedUsers().OnInstances("*").OnRulesets("*").Allow(WebUIActions.ReadOnly)));

            // Act
            var actual = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(User("dave"), "Pricing", null));

            // Assert
            actual.Should().Be(WebUIActions.InstanceView | WebUIActions.RqlUse);
        }

        [Fact]
        public async Task GetAllowedActionsAsync_GivenSeveralGrants_ReturnsUnion()
        {
            // Arrange
            var provider = CreateProvider(o => o
                .Grant(g => g.ToAuthenticatedUsers().OnInstances("*").OnRulesets("*").Allow(WebUIActions.InstanceView | WebUIActions.RulesetsList))
                .Grant(g => g.ToUser("Erin@Example.com").OnInstances("Pricing").OnRulesets("Discounts").Allow(WebUIActions.RulesMatch)));

            // Act
            var actual = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(User("erin@example.com"), "Pricing", "Discounts"));

            // Assert
            actual.Should().Be(WebUIActions.InstanceView | WebUIActions.RulesetsList | WebUIActions.RulesMatch);
        }

        [Fact]
        public async Task GetAllowedActionsAsync_GivenAnonymousGrant_AppliesOnlyToAnonymousVisitors()
        {
            // Arrange
            var provider = CreateProvider(o => o.Grant(g => g.ToAnonymousUsers().OnInstances("*").OnRulesets("*").Allow(WebUIActions.InstanceView | WebUIActions.RulesetsList)));

            // Act
            var anonymous = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(Anonymous, "Pricing", "Discounts"));
            var signedIn = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(User("frank"), "Pricing", "Discounts"));

            // Assert
            anonymous.Should().Be(WebUIActions.InstanceView | WebUIActions.RulesetsList);
            signedIn.Should().Be(WebUIActions.None);
        }

        [Fact]
        public async Task GetAllowedActionsAsync_GivenUserAndClaimGrants_NeverApplyToUnauthenticatedIdentities()
        {
            // Arrange
            var provider = CreateProvider(o => o
                .Grant(g => g.ToUser("ivan").OnInstances("*").OnRulesets("*").AllowAll())
                .Grant(g => g.ToClaim("groups", "pricing").OnInstances("*").OnRulesets("*").AllowAll()));
            var unauthenticated = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ivan"), new Claim("groups", "pricing")]));

            // Act
            var actual = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(unauthenticated, "Pricing", "Discounts"));

            // Assert
            actual.Should().Be(WebUIActions.None);
        }

        [Fact]
        public async Task IsAllowedAsync_GivenSomeActionsDenied_ReturnsFalse()
        {
            // Arrange
            var provider = CreateProvider(o => o.Grant(g => g.ToAuthenticatedUsers().OnInstances("*").OnRulesets("*").Allow(WebUIActions.RulesMatch)));
            var user = User("gina");

            // Act
            var match = await provider.IsAllowedAsync(new WebUIPermissionContext(user, "Pricing", "Discounts"), WebUIActions.RulesMatch);
            var matchAndExport = await provider.IsAllowedAsync(new WebUIPermissionContext(user, "Pricing", "Discounts"), WebUIActions.RulesMatch | WebUIActions.RulesExport);
            var none = await provider.IsAllowedAsync(new WebUIPermissionContext(user, "Pricing", "Discounts"), WebUIActions.None);

            // Assert
            match.Should().BeTrue();
            matchAndExport.Should().BeFalse();
            none.Should().BeFalse();
        }

        [Fact]
        public void Constructor_GivenInvalidGrants_ThrowsWithEveryProblem()
        {
            // Arrange
            var options = new WebUIAuthorizationOptions();
            options.Grants.Add(new WebUIPermissionGrant { Role = "a", Authenticated = true, Instances = { "*" }, Rulesets = { "*" }, Actions = { "*" } });
            options.Grants.Add(new WebUIPermissionGrant { Role = "b", Instances = { "*" }, Rulesets = { "*" }, Actions = { "Conditions.Read" } });
            options.Grants.Add(new WebUIPermissionGrant { Role = "c", Actions = { "Rules.Match" } });
            options.Grants.Add(new WebUIPermissionGrant { Claim = new WebUIClaimRequirement { Type = "groups" }, Instances = { "*" }, Actions = { "Instance.View" } });

            // Act
            var act = () => new GrantsPermissionProvider(options);

            // Assert
            act.Should().Throw<InvalidOperationException>()
                .Which.Message.Should().ContainAll(
                    "Grant #1: must apply to exactly one",
                    "Grant #2: unknown action 'Conditions.Read'",
                    "Grant #3: must list at least one instance",
                    "Grant #3: allows ruleset actions, so it must list at least one ruleset",
                    "Grant #4: a claim needs both a type and a value");
        }

        [Fact]
        public async Task Grants_GivenJsonConfiguration_BindAndEvaluate()
        {
            // Arrange
            const string json = """
                {
                  "Authorization": {
                    "Grants": [
                      { "Role": "rules-admin", "Instances": [ "*" ], "Rulesets": [ "*" ], "Actions": [ "*" ] },
                      { "Claim": { "Type": "groups", "Value": "pricing" }, "Instances": [ "Pricing" ], "Rulesets": [ "Discount*" ], "Actions": [ "Rules.ReadOnly", "Rules.Export" ] }
                    ]
                  }
                }
                """;
            var configuration = new ConfigurationBuilder()
                .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)))
                .Build();
            var options = new WebUIAuthorizationOptions();
            configuration.GetSection("Authorization").Bind(options);
            var provider = new GrantsPermissionProvider(options);

            // Act
            var actual = await provider.GetAllowedActionsAsync(new WebUIPermissionContext(User("hugo", claims: [new Claim("groups", "pricing")]), "Pricing", "Discounts"));

            // Assert
            options.Grants.Should().HaveCount(2);
            actual.Should().Be(WebUIActions.ReadOnly | WebUIActions.RulesExport);
        }

        private static GrantsPermissionProvider CreateProvider(Action<WebUIAuthorizationOptions> configure)
        {
            var options = new WebUIAuthorizationOptions();
            configure(options);
            return new GrantsPermissionProvider(options);
        }

        private static ClaimsPrincipal User(string name, string[] roles = null, Claim[] claims = null)
        {
            var identityClaims = new List<Claim> { new(ClaimTypes.Name, name) };
            foreach (var role in roles ?? Array.Empty<string>())
            {
                identityClaims.Add(new Claim(ClaimTypes.Role, role));
            }

            identityClaims.AddRange(claims ?? Array.Empty<Claim>());
            return new ClaimsPrincipal(new ClaimsIdentity(identityClaims, authenticationType: "Test"));
        }
    }
}
