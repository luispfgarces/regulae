namespace Regulae.WebUI.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Services;

    /// <summary>
    /// The data and behavior of the update rule modal. Dates are in UTC.
    /// </summary>
    internal sealed class UpdateRuleForm
    {
        private readonly AuthorizedRulesEngineInstance instance;
        private readonly DateTime? originalDateEnd;

        private UpdateRuleForm(AuthorizedRulesEngineInstance instance, Rule rule)
        {
            this.instance = instance;
            this.Rule = rule;
            this.Active = rule.Active;
            this.Priority = rule.Priority;

            // The date box has no fractions of a second, so they must not count as a change.
            var dateEnd = rule.DateEnd is { Kind: DateTimeKind.Local } localDateEnd ? localDateEnd.ToUniversalTime() : rule.DateEnd;
            this.originalDateEnd = dateEnd?.AddTicks(-(dateEnd.Value.Ticks % TimeSpan.TicksPerSecond));
            this.DateEnd = this.originalDateEnd;
            this.HasNoDateEnd = rule.DateEnd is null;
        }

        public bool Active { get; set; }

        public bool CanActivate { get; private init; }

        public bool CanUpdate { get; private init; }

        public DateTime? DateEnd { get; set; }

        public IReadOnlyList<string> Errors { get; private set; } = [];

        public bool HasChanges => this.HasActiveChanged || this.HasDateEndChanged || this.HasPriorityChanged;

        public bool HasNoDateEnd { get; set; }

        public int LargestPriority { get; private set; }

        public int? Priority { get; set; }

        /// <summary>
        /// Gets the rule as it was when the modal was opened.
        /// </summary>
        public Rule Rule { get; }

        private bool HasActiveChanged => this.Active != this.Rule.Active;

        private bool HasDateEndChanged => this.HasNoDateEnd
            ? this.originalDateEnd is not null
            : this.originalDateEnd is null || this.DateEnd?.Ticks != this.originalDateEnd.Value.Ticks;

        private bool HasPriorityChanged => this.Priority != this.Rule.Priority;

        /// <summary>
        /// Checks whether the user can read the rules of the ruleset and change something on them.
        /// </summary>
        public static async ValueTask<bool> CanOpenAsync(AuthorizedRulesEngineInstance instance, string ruleset)
            => await instance.IsAllowedAsync(WebUIActions.RulesRead, ruleset)
                && (await instance.IsAllowedAsync(WebUIActions.RulesUpdate, ruleset) || await instance.IsAllowedAsync(WebUIActions.RulesActivate, ruleset));

        /// <summary>
        /// Reads the rule again, because the list may be showing an old version of it.
        /// </summary>
        /// <returns>the form, or <c>null</c> when the rule doesn't exist or can't be updated by the user.</returns>
        public static async Task<UpdateRuleForm> LoadAsync(AuthorizedRulesEngineInstance instance, string ruleset, string name)
        {
            if (!await CanOpenAsync(instance, ruleset))
            {
                return null;
            }

            var (rule, largestPriority) = await ReadRuleAsync(instance, ruleset, name);
            return rule is null
                ? null
                : new UpdateRuleForm(instance, rule)
                {
                    CanActivate = await instance.IsAllowedAsync(WebUIActions.RulesActivate, ruleset),
                    CanUpdate = await instance.IsAllowedAsync(WebUIActions.RulesUpdate, ruleset),
                    LargestPriority = largestPriority,
                };
        }

        public async Task<bool> SaveAsync()
        {
            try
            {
                // Someone else may have changed the rule, and only what this user changed must be saved.
                var (rule, largestPriority) = await ReadRuleAsync(this.instance, this.Rule.Ruleset, this.Rule.Name);
                if (rule is null)
                {
                    this.Errors = [$"The rule '{this.Rule.Name}' no longer exists."];
                    return false;
                }

                this.LargestPriority = largestPriority;
                this.Errors = this.Validate();
                if (this.Errors.Count > 0)
                {
                    return false;
                }

                var result = await this.SaveChangesAsync(rule);
                this.Errors = result.Errors.Select(e => e.Message).ToArray();
                return result.IsSuccess;
            }
            catch (Exception exception)
            {
                // The rules engine wrapper has already logged it.
                this.Errors = [$"The rule could not be updated: {exception.Message}"];
                return false;
            }
        }

        private static async Task<(Rule Rule, int LargestPriority)> ReadRuleAsync(AuthorizedRulesEngineInstance instance, string ruleset, string name)
        {
            var rules = await instance.RulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue));
            var rule = rules.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.Ordinal));
            return (rule?.Clone(), rules.Select(r => r.Priority).DefaultIfEmpty().Max());
        }

        private Task<OperationResult> SaveChangesAsync(Rule rule)
        {
            if (!this.HasDateEndChanged && !this.HasPriorityChanged)
            {
                // Needs only the permission to activate rules.
                return this.Active ? this.instance.RulesEngine.ActivateRuleAsync(rule) : this.instance.RulesEngine.DeactivateRuleAsync(rule);
            }

            if (this.HasActiveChanged)
            {
                rule.Active = this.Active;
            }

            if (this.HasDateEndChanged)
            {
                rule.DateEnd = this.HasNoDateEnd ? null : DateTime.SpecifyKind(this.DateEnd.Value, DateTimeKind.Utc);
            }

            if (this.HasPriorityChanged)
            {
                rule.Priority = this.Priority.Value;
            }

            return this.instance.RulesEngine.UpdateRuleAsync(rule);
        }

        private List<string> Validate()
        {
            var errors = new List<string>();
            if (!this.HasChanges)
            {
                errors.Add("There are no changes to save.");
            }

            if (this.HasPriorityChanged && (this.Priority is null || this.Priority < 1 || this.Priority > this.LargestPriority))
            {
                errors.Add($"Enter a priority between 1 and {this.LargestPriority}.");
            }

            if (!this.HasNoDateEnd && this.DateEnd is null)
            {
                errors.Add("Enter the date end, or select \"No end date\".");
            }

            return errors;
        }
    }
}
