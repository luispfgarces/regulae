namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Claims;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;
    using Regulae;
    using Regulae.WebUI.Changes;

    /// <summary>
    /// Wraps a rules engine for one Web UI user and instance, checking every call against the
    /// user's permissions. Pages and RQL check permissions before calling the engine, so this is
    /// a safety net: reaching a denied read here means a check was missed, which is a bug.
    /// Every attempt to change something is logged and reported to the change listeners.
    /// </summary>
    internal sealed class AuthorizingRulesEngine : IRulesEngine
    {
        internal const string AccessDeniedErrorCode = "WebUI.AccessDenied";
        internal const string ChangesNotAllowedErrorCode = "WebUI.ChangesNotAllowed";

        internal const WebUIActions ChangeActions = WebUIActions.RulesCreate
            | WebUIActions.RulesUpdate
            | WebUIActions.RulesActivate
            | WebUIActions.RulesImport
            | WebUIActions.RulesetsCreate
            | WebUIActions.ConditionsCreate
            | WebUIActions.InstanceAdmin;

        private readonly bool allowChanges;
        private readonly IRulesEngine inner;
        private readonly string instanceName;
        private readonly Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync;
        private readonly IReadOnlyCollection<IWebUIChangeListener> listeners;
        private readonly ILogger logger;
        private readonly ClaimsPrincipal user;
        private readonly string userName;

        public AuthorizingRulesEngine(
            IRulesEngine inner,
            string instanceName,
            ClaimsPrincipal user,
            Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync,
            ILogger logger,
            IEnumerable<IWebUIChangeListener> listeners,
            bool allowChanges)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.instanceName = instanceName;
            this.user = user;
            this.userName = user.Identity?.Name ?? "(anonymous)";
            this.isAllowedAsync = isAllowedAsync ?? throw new ArgumentNullException(nameof(isAllowedAsync));
            this.logger = logger;
            this.listeners = listeners.ToArray();
            this.allowChanges = allowChanges;
        }

        /// <summary>
        /// Gets the engine options. They describe how the engine evaluates rules, hold no rule data,
        /// and pages need them to render, so they are not guarded.
        /// </summary>
        public IRulesEngineOptions Options => this.inner.Options;

        public Task<OperationResult> ActivateRuleAsync(Rule rule)
            => this.ChangeRuleAsync(WebUIActions.RulesActivate, rule, active: true, () => this.inner.ActivateRuleAsync(rule));

        public Task<OperationResult> AddRuleAsync(Rule rule, RuleAddPriorityOption ruleAddPriorityOption)
            => this.ChangeAsync(new Change
            {
                Action = WebUIActions.RulesCreate,
                Ruleset = rule?.Ruleset,
                RuleName = rule?.Name,
                GetAfterAsync = isSaved => this.GetRuleAfterAsync(rule, rule?.Clone(), isSaved),
                SaveAsync = () => this.inner.AddRuleAsync(rule, ruleAddPriorityOption),
            });

        public Task<OperationResult> CreateConditionAsync(string name, DataTypes dataType)
            => this.ChangeAsync(new Change
            {
                Action = WebUIActions.ConditionsCreate,
                GetAfterAsync = _ => Task.FromResult(new WebUIChangeState(new Condition(name, DateTime.UtcNow, dataType))),
                SaveAsync = () => this.inner.CreateConditionAsync(name, dataType),
            });

        public Task<OperationResult> CreateRulesetAsync(string ruleset)
            => this.ChangeAsync(new Change
            {
                Action = WebUIActions.RulesetsCreate,
                IsInstanceScoped = true,
                Ruleset = ruleset,
                SaveAsync = () => this.inner.CreateRulesetAsync(ruleset),
            });

        public Task<OperationResult> DeactivateRuleAsync(Rule rule)
            => this.ChangeRuleAsync(WebUIActions.RulesActivate, rule, active: false, () => this.inner.DeactivateRuleAsync(rule));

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
            => this.ChangeAsync(new Change
            {
                Action = WebUIActions.RulesUpdate,
                AlsoRequires = WebUIActions.RulesRead,
                Ruleset = ruleset,
                GetAfterAsync = _ => Task.FromResult(new WebUIChangeState(ruleNames?.ToArray() ?? [])),
                GetBeforeAsync = async () => new WebUIChangeState(
                    (await this.GetStoredRulesAsync(ruleset).ConfigureAwait(false)).OrderBy(r => r.Priority).Select(r => r.Name).ToArray()),
                SaveAsync = () => this.inner.ReorderRulesAsync(ruleset, ruleNames),
            });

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
            => this.ChangeRuleAsync(WebUIActions.RulesUpdate, rule, rule?.Active, () => this.inner.UpdateRuleAsync(rule));

        private static WebUIActions GetRequiredActions(Rule storedRule, Rule rule, bool active)
        {
            var actions = WebUIActions.None;
            if (storedRule.Active != active)
            {
                actions |= WebUIActions.RulesActivate;
            }

            if (storedRule.Priority != rule.Priority || ToUtc(storedRule.DateEnd) != ToUtc(rule.DateEnd))
            {
                actions |= WebUIActions.RulesUpdate;
            }

            return actions;

            static DateTime? ToUtc(DateTime? date) => date is { Kind: DateTimeKind.Local } localDate ? localDate.ToUniversalTime() : date;
        }

        private static OperationError CreateDeniedError(string code, string message) => OperationError.Create(code, $"Access denied: {message}");

        private async Task<OperationResult> ChangeAsync(Change change)
        {
            // Reading the rules is only worth it when someone listens.
            var before = this.listeners.Count > 0 && change.GetBeforeAsync is not null
                ? await this.TryGetStateAsync(change.GetBeforeAsync).ConfigureAwait(false)
                : null;

            OperationResult result = null;
            Exception exception = null;
            var outcome = WebUIChangeOutcomes.Denied;
            try
            {
                var deniedError = await this.GetDeniedErrorAsync(change).ConfigureAwait(false);
                if (deniedError is not null)
                {
                    result = Operation.Failure(deniedError);
                    return result;
                }

                result = await change.SaveAsync().ConfigureAwait(false);
                outcome = result.IsSuccess ? WebUIChangeOutcomes.Succeeded : WebUIChangeOutcomes.Failed;
                return result;
            }
            catch (Exception ex)
            {
                exception = ex;
                outcome = WebUIChangeOutcomes.Error;
                throw;
            }
            finally
            {
                this.LogChange(change, outcome, result, exception);
                if (this.listeners.Count > 0)
                {
                    var after = change.GetAfterAsync is not null
                        ? await this.TryGetStateAsync(() => change.GetAfterAsync(outcome == WebUIChangeOutcomes.Succeeded)).ConfigureAwait(false)
                        : null;
                    await this.NotifyListenersAsync(new WebUIChangeContext
                    {
                        Action = change.Action,
                        After = after,
                        Before = before,
                        Errors = result?.Errors.ToArray() ?? [],
                        Exception = exception,
                        Instance = this.instanceName,
                        OccurredAt = DateTime.UtcNow,
                        Outcome = outcome,
                        Ruleset = change.Ruleset,
                        User = this.user,
                    }).ConfigureAwait(false);
                }
            }
        }

        private async Task<OperationResult> ChangeRuleAsync(WebUIActions action, Rule rule, bool? active, Func<Task<OperationResult>> saveAsync)
        {
            // What changes on the rule decides the permissions needed.
            var before = rule is null
                ? null
                : await this.TryGetStateAsync(async () => new WebUIChangeState(await this.GetStoredRuleAsync(rule).ConfigureAwait(false))).ConfigureAwait(false);
            var storedRule = before?.Rule;
            return await this.ChangeAsync(new Change
            {
                Action = action,
                AlsoRequires = storedRule is null ? WebUIActions.RulesActivate | WebUIActions.RulesUpdate : GetRequiredActions(storedRule, rule, active ?? rule.Active),
                Ruleset = rule?.Ruleset,
                RuleName = rule?.Name,
                GetAfterAsync = isSaved =>
                {
                    var attemptedRule = storedRule?.WithUpdatesFrom(rule) ?? rule?.Clone();
                    if (attemptedRule is not null)
                    {
                        attemptedRule.Active = active ?? attemptedRule.Active;
                    }

                    return this.GetRuleAfterAsync(rule, attemptedRule, isSaved);
                },
                GetBeforeAsync = () => Task.FromResult(storedRule is null ? null : before),
                SaveAsync = saveAsync,
            }).ConfigureAwait(false);
        }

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

        private async ValueTask<OperationError> GetDeniedErrorAsync(Change change)
        {
            if (!this.allowChanges)
            {
                return CreateDeniedError(ChangesNotAllowedErrorCode, "this Web UI doesn't allow changes.");
            }

            var permissionRuleset = change.IsInstanceScoped ? null : change.Ruleset;
            return await this.isAllowedAsync(change.Action | change.AlsoRequires, permissionRuleset).ConfigureAwait(false)
                ? null
                : CreateDeniedError(AccessDeniedErrorCode, $"you don't have permission to perform {change.Action | change.AlsoRequires}.");
        }

        private async Task<WebUIChangeState> GetRuleAfterAsync(Rule rule, Rule attemptedRule, bool isSaved)
        {
            // The rules engine may have saved another priority, e.g. when it is greater than the largest one.
            var ruleAfter = isSaved ? await this.GetStoredRuleAsync(rule).ConfigureAwait(false) : attemptedRule;
            return ruleAfter is null ? null : new WebUIChangeState(ruleAfter);
        }

        private async Task<Rule> GetStoredRuleAsync(Rule rule)
            => (await this.GetStoredRulesAsync(rule.Ruleset).ConfigureAwait(false)).FirstOrDefault(r => string.Equals(r.Name, rule.Name, StringComparison.Ordinal))?.Clone();

        private Task<IReadOnlyCollection<Rule>> GetStoredRulesAsync(string ruleset)
            => this.inner.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue));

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

        private void LogChange(Change change, WebUIChangeOutcomes outcome, OperationResult result, Exception exception)
        {
            var level = outcome switch
            {
                WebUIChangeOutcomes.Succeeded => LogLevel.Information,
                WebUIChangeOutcomes.Error => LogLevel.Error,
                _ => LogLevel.Warning,
            };
            this.logger?.Log(
                level,
                exception,
                "Regulae Web UI change {Action} by user '{User}' on instance '{Instance}', ruleset '{Ruleset}', rule '{Rule}': {Outcome}. {Errors}",
                change.Action,
                this.userName,
                this.instanceName,
                change.Ruleset,
                change.RuleName,
                outcome,
                string.Join(' ', result?.Errors.Select(e => e.Message) ?? []));
        }

        private async Task NotifyListenersAsync(WebUIChangeContext context)
        {
            foreach (var listener in this.listeners)
            {
                try
                {
                    await listener.OnChangeAsync(context).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    this.logger?.LogError(
                        exception,
                        "Regulae Web UI change listener '{Listener}' failed on {Action} by user '{User}' on instance '{Instance}', ruleset '{Ruleset}'.",
                        listener.GetType().FullName,
                        context.Action,
                        this.userName,
                        this.instanceName,
                        context.Ruleset);
                }
            }
        }

        private async Task<WebUIChangeState> TryGetStateAsync(Func<Task<WebUIChangeState>> getStateAsync)
        {
            try
            {
                return await getStateAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // Describing the change must not prevent it, nor hide its result.
                this.logger?.LogWarning(exception, "Regulae Web UI could not read the rules to describe a change on instance '{Instance}'.", this.instanceName);
                return null;
            }
        }

        private static bool IsSingle(WebUIActions value) => (value & (value - 1)) == WebUIActions.None;

        private sealed class Change
        {
            public WebUIActions Action { get; init; }

            public WebUIActions AlsoRequires { get; init; }

            public Func<bool, Task<WebUIChangeState>> GetAfterAsync { get; init; }

            public Func<Task<WebUIChangeState>> GetBeforeAsync { get; init; }

            public bool IsInstanceScoped { get; init; }

            public string RuleName { get; init; }

            public string Ruleset { get; init; }

            public Func<Task<OperationResult>> SaveAsync { get; init; }
        }
    }
}
