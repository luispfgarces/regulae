namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Claims;
    using System.Threading.Tasks;

    /// <summary>
    /// Evaluates the permission grants from <see cref="WebUIAuthorizationOptions"/>. A user's
    /// allowed actions are the union of every grant that applies to them.
    /// </summary>
    internal sealed class GrantsPermissionProvider : IWebUIPermissionProvider
    {
        internal const WebUIActions InstanceScopedActions = WebUIActions.InstanceView
            | WebUIActions.InstanceViewOptions
            | WebUIActions.RqlUse
            | WebUIActions.RulesetsCreate
            | WebUIActions.ConditionsCreate
            | WebUIActions.InstanceAdmin;

        internal const WebUIActions RulesetScopedActions = WebUIActions.All & ~InstanceScopedActions;

        private readonly CompiledGrant[] grants;

        public GrantsPermissionProvider(WebUIAuthorizationOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            var errors = new List<string>();
            this.grants = (options.Grants ?? Array.Empty<WebUIPermissionGrant>())
                .Select((grant, index) => Compile(grant, index, errors))
                .ToArray();

            if (errors.Count > 0)
            {
                // Invalid configuration is a startup error, reported once with every problem found.
                throw new InvalidOperationException(
                    "The Regulae Web UI authorization configuration is invalid:" + Environment.NewLine + " - " + string.Join(Environment.NewLine + " - ", errors));
            }
        }

        public ValueTask<WebUIActions> GetAllowedActionsAsync(WebUIPermissionContext context)
        {
            var (user, instance, ruleset) = (context.User, context.Instance, context.Ruleset);
            var allowed = WebUIActions.None;
            if (instance is null)
            {
                return new ValueTask<WebUIActions>(allowed);
            }

            foreach (var grant in this.grants)
            {
                if (!grant.AppliesTo(user) || !MatchesAny(grant.Instances, instance))
                {
                    continue;
                }

                allowed |= grant.Actions & InstanceScopedActions;
                if (ruleset is not null && MatchesAny(grant.Rulesets, ruleset))
                {
                    allowed |= grant.Actions & RulesetScopedActions;
                }
            }

            return new ValueTask<WebUIActions>(allowed);
        }

        private static CompiledGrant Compile(WebUIPermissionGrant grant, int index, List<string> errors)
        {
            var prefix = $"Grant #{index + 1}:";
            if (grant is null)
            {
                errors.Add($"{prefix} is null.");
                return CompiledGrant.Never;
            }

            var subjects = ResolveSubjects(grant, prefix, errors);
            if (subjects.Count != 1)
            {
                errors.Add($"{prefix} must apply to exactly one of Role, User, Claim, Authenticated or Anonymous (found {subjects.Count}).");
            }

            var actions = ParseActions(grant, prefix, errors);
            if (actions == WebUIActions.None)
            {
                errors.Add($"{prefix} must allow at least one action.");
            }

            var instances = Clean(grant.Instances);
            if (instances.Length == 0)
            {
                errors.Add($"{prefix} must list at least one instance; use \"*\" for every instance.");
            }

            var rulesets = Clean(grant.Rulesets);
            if (rulesets.Length == 0 && (actions & RulesetScopedActions) != WebUIActions.None)
            {
                errors.Add($"{prefix} allows ruleset actions, so it must list at least one ruleset; use \"*\" for every ruleset.");
            }

            return subjects.Count == 1
                ? new CompiledGrant(subjects[0], instances, rulesets, actions)
                : CompiledGrant.Never;
        }

        private static WebUIActions ParseActions(WebUIPermissionGrant grant, string prefix, List<string> errors)
        {
            var actions = WebUIActions.None;
            foreach (var name in grant.Actions ?? Array.Empty<string>())
            {
                if (WebUIActionNames.TryParse(name, out var parsed))
                {
                    actions |= parsed;
                }
                else
                {
                    errors.Add($"{prefix} unknown action '{name}'. Known actions: {string.Join(", ", WebUIActionNames.KnownNames)}.");
                }
            }

            return actions;
        }

        private static List<Func<ClaimsPrincipal, bool>> ResolveSubjects(WebUIPermissionGrant grant, string prefix, List<string> errors)
        {
            var subjects = new List<Func<ClaimsPrincipal, bool>>();
            if (!string.IsNullOrWhiteSpace(grant.Role))
            {
                var role = grant.Role;
                subjects.Add(user => user.IsInRole(role));
            }

            if (!string.IsNullOrWhiteSpace(grant.User))
            {
                var userName = grant.User;
                subjects.Add(user => IsAuthenticated(user) && string.Equals(user.Identity.Name, userName, StringComparison.OrdinalIgnoreCase));
            }

            if (grant.Claim is not null)
            {
                if (string.IsNullOrWhiteSpace(grant.Claim.Type) || grant.Claim.Value is null)
                {
                    errors.Add($"{prefix} a claim needs both a type and a value.");
                }
                else
                {
                    var claim = grant.Claim;
                    subjects.Add(user => IsAuthenticated(user) && user.HasClaim(claim.Type, claim.Value));
                }
            }

            if (grant.Authenticated)
            {
                subjects.Add(IsAuthenticated);
            }

            if (grant.Anonymous)
            {
                subjects.Add(user => !IsAuthenticated(user));
            }

            return subjects;
        }

        private static string[] Clean(IList<string> names)
            => (names ?? Array.Empty<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToArray();

        private static bool IsAuthenticated(ClaimsPrincipal user) => user?.Identity?.IsAuthenticated == true;

        private static bool MatchesAny(string[] patterns, string value)
        {
            foreach (var pattern in patterns)
            {
                if (WildcardPattern.IsMatch(pattern, value))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class CompiledGrant
        {
            private readonly Func<ClaimsPrincipal, bool> subject;

            public CompiledGrant(Func<ClaimsPrincipal, bool> subject, string[] instances, string[] rulesets, WebUIActions actions)
            {
                this.subject = subject;
                this.Instances = instances;
                this.Rulesets = rulesets;
                this.Actions = actions;
            }

            public static CompiledGrant Never { get; } = new CompiledGrant(_ => false, Array.Empty<string>(), Array.Empty<string>(), WebUIActions.None);

            public WebUIActions Actions { get; }

            public string[] Instances { get; }

            public string[] Rulesets { get; }

            public bool AppliesTo(ClaimsPrincipal user) => user is not null && this.subject(user);
        }
    }
}
