namespace Regulae.Generic
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Builder.Validation;

    /// <summary>
    /// Exposes rules engine logic to provide rule matches to requests.
    /// </summary>
    /// <typeparam name="TRuleset">The ruleset type that strongly types rulesets.</typeparam>
    /// <typeparam name="TCondition">The condition type that strongly types conditions.</typeparam>
    public class RulesEngine<TRuleset, TCondition> : IRulesEngine<TRuleset, TCondition>
        where TRuleset : notnull
        where TCondition : notnull
    {
        private readonly GenericRuleValidator<TRuleset, TCondition> ruleValidator = GenericRuleValidator<TRuleset, TCondition>.Instance;
        private readonly IRulesEngine wrappedRulesEngine;

        internal RulesEngine(IRulesEngine wrappedRulesEngine)
        {
            this.wrappedRulesEngine = wrappedRulesEngine;
        }

        /// <inheritdoc/>
        public IRulesEngineOptions Options => this.wrappedRulesEngine.Options;

        /// <inheritdoc/>
        public Task<OperationResult> ActivateRuleAsync(Rule<TRuleset, TCondition> rule)
        {
            ArgumentNullException.ThrowIfNull(rule);

            // Implicit conversion from Rule<TRuleset, TCondition> to Rule.
            return this.wrappedRulesEngine.ActivateRuleAsync(rule);
        }

        /// <inheritdoc/>
        public Task<OperationResult> AddRuleAsync(Rule<TRuleset, TCondition> rule, RuleAddPriorityOption ruleAddPriorityOption)
        {
            ArgumentNullException.ThrowIfNull(rule);

            // Implicit conversion from Rule<TRuleset, TCondition> to Rule.
            return this.wrappedRulesEngine.AddRuleAsync(rule, ruleAddPriorityOption);
        }

        /// <inheritdoc/>
        public Task<OperationResult> CreateConditionAsync(TCondition name, DataTypes dataType)
        {
            var conditionNameAsString = GenericConversions.Convert(name);
            return this.wrappedRulesEngine.CreateConditionAsync(conditionNameAsString, dataType);
        }

        /// <inheritdoc/>
        public async Task CreateRulesetAsync(TRuleset ruleset)
        {
            var rulesetAsString = GenericConversions.Convert(ruleset);
            await this.wrappedRulesEngine.CreateRulesetAsync(rulesetAsString).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public Task<OperationResult> DeactivateRuleAsync(Rule<TRuleset, TCondition> rule)
        {
            ArgumentNullException.ThrowIfNull(rule);

            // Implicit conversion from Rule<TRuleset, TCondition> to Rule.
            return this.wrappedRulesEngine.DeactivateRuleAsync(rule);
        }

        /// <inheritdoc/>
        public async Task<IReadOnlyDictionary<TRuleset, Ruleset<TRuleset>>> GetRulesetsAsync()
        {
            var rulesets = await this.wrappedRulesEngine.GetRulesetsAsync().ConfigureAwait(false);

            return rulesets.Select(x => new Ruleset<TRuleset>(x.Value)).ToDictionary(x => x.Name);
        }

        /// <inheritdoc/>
        public async Task<IReadOnlyCollection<TCondition>> GetUniqueConditionsAsync(TRuleset ruleset, DateTime dateBegin, DateTime dateEnd)
        {
            var rulesetAsString = GenericConversions.Convert(ruleset);
            var conditions = await this.wrappedRulesEngine.GetUniqueConditionsAsync(rulesetAsString, dateBegin, dateEnd).ConfigureAwait(false);
            return conditions.Select(t => GenericConversions.Convert<TCondition>(t)).ToArray();
        }

        /// <inheritdoc/>
        public async Task<IReadOnlyCollection<Rule<TRuleset, TCondition>>> MatchManyAsync(
            TRuleset ruleset,
            DateTime matchDateTime,
            IDictionary<TCondition, object> conditions)
        {
            var rulesetAsString = GenericConversions.Convert(ruleset);
            var conditionsConverted = conditions.ToDictionary(c => GenericConversions.Convert(c.Key), c => c.Value, StringComparer.Ordinal);
            var rules = await this.wrappedRulesEngine.MatchManyAsync(
                rulesetAsString,
                matchDateTime,
                conditionsConverted).ConfigureAwait(false);

            return rules.Select(r => r.ToGenericRule<TRuleset, TCondition>()).ToArray();
        }

        /// <inheritdoc/>
        public async Task<Rule<TRuleset, TCondition>> MatchOneAsync(
            TRuleset ruleset,
            DateTime matchDateTime,
            IDictionary<TCondition, object> conditions)
        {
            var rulesetAsString = GenericConversions.Convert(ruleset);
            var conditionsConverted = new Dictionary<string, object>(conditions.Count, StringComparer.Ordinal);
            foreach (var condition in conditions)
            {
                conditionsConverted[GenericConversions.Convert(condition.Key)] = condition.Value;
            }

            var rule = await this.wrappedRulesEngine.MatchOneAsync(
                rulesetAsString,
                matchDateTime,
                conditionsConverted).ConfigureAwait(false);

            return rule?.ToGenericRule<TRuleset, TCondition>()!;
        }

        /// <inheritdoc/>
        public Task<OperationResult> ReorderRulesAsync(TRuleset ruleset, IReadOnlyList<string> ruleNames)
            => this.wrappedRulesEngine.ReorderRulesAsync(GenericConversions.Convert(ruleset), ruleNames);

        /// <inheritdoc/>
        public async Task<IReadOnlyCollection<Rule<TRuleset, TCondition>>> SearchAsync(SearchArgs<TRuleset, TCondition> searchArgs)
        {
            ArgumentNullException.ThrowIfNull(searchArgs);

            var rulesetAsString = GenericConversions.Convert(searchArgs.Ruleset);
            var searchArgsNew = searchArgs.Active.HasValue
                ? new SearchArgs<string, string>(rulesetAsString, searchArgs.DateBegin, searchArgs.DateEnd, searchArgs.Active.Value)
                : new SearchArgs<string, string>(rulesetAsString, searchArgs.DateBegin, searchArgs.DateEnd);
            searchArgsNew.Conditions = searchArgs.Conditions.ToDictionary(c => GenericConversions.Convert(c.Key), c => c.Value, StringComparer.Ordinal);
            searchArgsNew.ExcludeRulesWithoutSearchConditions = searchArgs.ExcludeRulesWithoutSearchConditions;

            var rules = await this.wrappedRulesEngine.SearchAsync(searchArgsNew).ConfigureAwait(false);

            return rules.Select(r => r.ToGenericRule<TRuleset, TCondition>()).ToArray();
        }

        /// <inheritdoc/>
        public Task<OperationResult> UpdateRuleAsync(Rule<TRuleset, TCondition> rule)
        {
            ArgumentNullException.ThrowIfNull(rule);

            // Implicit conversion from Rule<TRuleset, TCondition> to Rule.
            return this.wrappedRulesEngine.UpdateRuleAsync(rule);
        }
    }
}