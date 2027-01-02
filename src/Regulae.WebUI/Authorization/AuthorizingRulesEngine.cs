namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;
    using Regulae;

    /// <summary>
    /// Wraps a rules engine for one Web UI user and instance, checking every call against the
    /// user's permissions. Pages and RQL check permissions before calling the engine, so this is
    /// a safety net: reaching a denied read here means a check was missed, which is a bug.
    /// </summary>
    internal sealed class AuthorizingRulesEngine : IRulesEngine
    {
        internal const string AccessDeniedErrorCode = "WebUI.AccessDenied";

        private readonly IRulesEngine inner;
        private readonly string instanceName;
        private readonly Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync;
        private readonly ILogger logger;
        private readonly string userName;

        public AuthorizingRulesEngine(
            IRulesEngine inner,
            string instanceName,
            string userName,
            Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync,
            ILogger logger)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.instanceName = instanceName;
            this.userName = userName;
            this.isAllowedAsync = isAllowedAsync ?? throw new ArgumentNullException(nameof(isAllowedAsync));
            this.logger = logger;
        }

        /// <summary>
        /// Gets the engine options. They describe how the engine evaluates rules, hold no rule data,
        /// and pages need them to render, so they are not guarded.
        /// </summary>
        public IRulesEngineOptions Options => this.inner.Options;

        public Task<OperationResult> ActivateRuleAsync(Rule rule)
            => this.GuardWriteAsync(WebUIActions.RulesActivate, rule?.Ruleset, () => this.inner.ActivateRuleAsync(rule));

        public Task<OperationResult> AddRuleAsync(Rule rule, RuleAddPriorityOption ruleAddPriorityOption)
            => this.GuardWriteAsync(WebUIActions.RulesCreate, rule?.Ruleset, () => this.inner.AddRuleAsync(rule, ruleAddPriorityOption));

        public Task<OperationResult> CreateConditionAsync(string name, DataTypes dataType)
            => this.GuardWriteAsync(WebUIActions.ConditionsCreate, ruleset: null, () => this.inner.CreateConditionAsync(name, dataType));

        public Task<OperationResult> CreateRulesetAsync(string ruleset)
            => this.GuardWriteAsync(WebUIActions.RulesetsCreate, ruleset: null, () => this.inner.CreateRulesetAsync(ruleset));

        public Task<OperationResult> DeactivateRuleAsync(Rule rule)
            => this.GuardWriteAsync(WebUIActions.RulesActivate, rule?.Ruleset, () => this.inner.DeactivateRuleAsync(rule));

        public async Task<IReadOnlyDictionary<string, Condition>> GetConditionsAsync()
        {
            await this.EnsureAllowedAsync(WebUIActions.InstanceView, ruleset: null, "read the conditions of").ConfigureAwait(false);
            return await this.inner.GetConditionsAsync().ConfigureAwait(false);
        }

        public async Task<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync()
        {
            var rulesets = await this.inner.GetRulesetsAsync().ConfigureAwait(false);
            var allowed = new Dictionary<string, Ruleset>(rulesets.Count, StringComparer.Ordinal);
            foreach (var ruleset in rulesets)
            {
                if (await this.isAllowedAsync(WebUIActions.RulesetsList, ruleset.Key).ConfigureAwait(false))
                {
                    allowed.Add(ruleset.Key, ruleset.Value);
                }
            }

            return allowed;
        }

        public async Task<IReadOnlyCollection<string>> GetUniqueConditionsAsync(string ruleset, DateTime dateBegin, DateTime dateEnd)
        {
            if (!await this.IsAllowedAnyAsync(WebUIActions.RulesRead | WebUIActions.RulesSearch | WebUIActions.RulesMatch, ruleset).ConfigureAwait(false))
            {
                throw this.Denied(WebUIActions.RulesRead | WebUIActions.RulesSearch | WebUIActions.RulesMatch, ruleset, "read the conditions of");
            }

            return await this.inner.GetUniqueConditionsAsync(ruleset, dateBegin, dateEnd).ConfigureAwait(false);
        }

        public async Task<IReadOnlyCollection<Rule>> MatchManyAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions)
        {
            await this.EnsureAllowedAsync(WebUIActions.RulesMatch, ruleset, "match rules on").ConfigureAwait(false);
            return await this.inner.MatchManyAsync(ruleset, matchDateTime, conditions).ConfigureAwait(false);
        }

        public async Task<Rule> MatchOneAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions)
        {
            await this.EnsureAllowedAsync(WebUIActions.RulesMatch, ruleset, "match rules on").ConfigureAwait(false);
            return await this.inner.MatchOneAsync(ruleset, matchDateTime, conditions).ConfigureAwait(false);
        }

        public Task<OperationResult> ReorderRulesAsync(string ruleset, IReadOnlyList<string> ruleNames)
            => this.GuardWriteAsync(
                WebUIActions.RulesUpdate,
                ruleset,
                () => this.GuardWriteAsync(WebUIActions.RulesRead, ruleset, () => this.inner.ReorderRulesAsync(ruleset, ruleNames)));

        public async Task<IReadOnlyCollection<Rule>> SearchAsync(SearchArgs<string, string> searchArgs)
        {
            ArgumentNullException.ThrowIfNull(searchArgs);

            // An unfiltered search (no conditions, nothing excluded) lists every rule, so it is a
            // read. Anything filtered by conditions is a search, which is what RQL SEARCH does.
            var isFiltered = searchArgs.Conditions is { Count: > 0 } || searchArgs.ExcludeRulesWithoutSearchConditions;
            var (action, description) = isFiltered
                ? (WebUIActions.RulesSearch, "search rules on")
                : (WebUIActions.RulesRead, "read rules of");
            await this.EnsureAllowedAsync(action, searchArgs.Ruleset, description).ConfigureAwait(false);
            return await this.inner.SearchAsync(searchArgs).ConfigureAwait(false);
        }

        public Task<OperationResult> UpdateRuleAsync(Rule rule)
            => this.GuardWriteAsync(WebUIActions.RulesUpdate, rule?.Ruleset, () => this.inner.UpdateRuleAsync(rule));

        private UnauthorizedAccessException Denied(WebUIActions action, string ruleset, string description)
        {
            this.logger?.LogError(
                "Regulae Web UI permission check was missed: user '{User}' reached a denied {Action} on instance '{Instance}', ruleset '{Ruleset}'.",
                this.userName,
                action,
                this.instanceName,
                ruleset);
            return new UnauthorizedAccessException(ruleset is null
                ? $"you don't have permission to {description} instance '{this.instanceName}'"
                : $"you don't have permission to {description} ruleset '{ruleset}'");
        }

        private async ValueTask EnsureAllowedAsync(WebUIActions action, string ruleset, string description)
        {
            if (!await this.isAllowedAsync(action, ruleset).ConfigureAwait(false))
            {
                throw this.Denied(action, ruleset, description);
            }
        }

        private async Task<OperationResult> GuardWriteAsync(WebUIActions action, string ruleset, Func<Task<OperationResult>> write)
        {
            if (await this.isAllowedAsync(action, ruleset).ConfigureAwait(false))
            {
                return await write().ConfigureAwait(false);
            }

            this.logger?.LogWarning(
                "Regulae Web UI denied {Action} to user '{User}' on instance '{Instance}', ruleset '{Ruleset}'.",
                action,
                this.userName,
                this.instanceName,
                ruleset);
            return Operation.Failure(OperationError.Create(AccessDeniedErrorCode, $"Access denied: you don't have permission to perform {action}."));
        }

        private async ValueTask<bool> IsAllowedAnyAsync(WebUIActions actions, string ruleset)
        {
            foreach (WebUIActions action in Enum.GetValues(typeof(WebUIActions)))
            {
                if (action != WebUIActions.None && (actions & action) == action && IsSingle(action)
                    && await this.isAllowedAsync(action, ruleset).ConfigureAwait(false))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSingle(WebUIActions value) => (value & (value - 1)) == WebUIActions.None;
    }
}
