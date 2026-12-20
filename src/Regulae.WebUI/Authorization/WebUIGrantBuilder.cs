namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Linq;

    /// <summary>
    /// Builds a <see cref="WebUIPermissionGrant"/>.
    /// </summary>
    public sealed class WebUIGrantBuilder
    {
        private readonly WebUIPermissionGrant grant = new WebUIPermissionGrant();

        /// <summary>
        /// Allows the given actions.
        /// </summary>
        /// <param name="actions">The actions.</param>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder Allow(WebUIActions actions)
        {
            if (actions == WebUIActions.All)
            {
                this.grant.Actions.Add("*");
                return this;
            }

            foreach (var name in WebUIActionNames.KnownNames)
            {
                WebUIActionNames.TryParse(name, out var value);
                if (IsSingleAction(value) && (actions & value) == value)
                {
                    this.grant.Actions.Add(name);
                }
            }

            return this;
        }

        /// <summary>
        /// Allows every action, including the ones reserved for future use.
        /// </summary>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder AllowAll() => this.Allow(WebUIActions.All);

        /// <summary>
        /// Covers the given instances (names accept <c>*</c> wildcards).
        /// </summary>
        /// <param name="instances">The instance names.</param>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder OnInstances(params string[] instances)
        {
            foreach (var instance in instances ?? Array.Empty<string>())
            {
                this.grant.Instances.Add(instance);
            }

            return this;
        }

        /// <summary>
        /// Covers the given rulesets (names accept <c>*</c> wildcards).
        /// </summary>
        /// <param name="rulesets">The ruleset names.</param>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder OnRulesets(params string[] rulesets)
        {
            foreach (var ruleset in rulesets ?? Array.Empty<string>())
            {
                this.grant.Rulesets.Add(ruleset);
            }

            return this;
        }

        /// <summary>
        /// Applies the grant to anonymous visitors.
        /// </summary>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder ToAnonymousUsers()
        {
            this.grant.Anonymous = true;
            return this;
        }

        /// <summary>
        /// Applies the grant to every signed-in user.
        /// </summary>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder ToAuthenticatedUsers()
        {
            this.grant.Authenticated = true;
            return this;
        }

        /// <summary>
        /// Applies the grant to users with the given claim.
        /// </summary>
        /// <param name="type">The claim type.</param>
        /// <param name="value">The claim value.</param>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder ToClaim(string type, string value)
        {
            this.grant.Claim = new WebUIClaimRequirement { Type = type, Value = value };
            return this;
        }

        /// <summary>
        /// Applies the grant to users with the given role.
        /// </summary>
        /// <param name="role">The role.</param>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder ToRole(string role)
        {
            this.grant.Role = role;
            return this;
        }

        /// <summary>
        /// Applies the grant to the user with the given name.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <returns>The builder.</returns>
        public WebUIGrantBuilder ToUser(string userName)
        {
            this.grant.User = userName;
            return this;
        }

        internal WebUIPermissionGrant Build()
        {
            this.grant.Actions = this.grant.Actions.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return this.grant;
        }

        private static bool IsSingleAction(WebUIActions value) => value != WebUIActions.None && (value & (value - 1)) == WebUIActions.None;
    }
}
