namespace Regulae.Rql.IntegrationTests.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Regulae;

    /// <summary>
    /// Simulates an authorizing wrapper reached without a prior permission check: the read calls RQL
    /// makes to match, search and suggest conditions are denied by throwing, and every other call goes to
    /// the wrapped engine.
    /// </summary>
    internal sealed class DenyingRulesEngine : IRulesEngine
    {
        private readonly IRulesEngine inner;

        public DenyingRulesEngine(IRulesEngine inner)
        {
            this.inner = inner;
        }

        public IRulesEngineOptions Options => this.inner.Options;

        public Task<OperationResult> ActivateRuleAsync(Rule rule) => this.inner.ActivateRuleAsync(rule);

        public Task<OperationResult> AddRuleAsync(Rule rule, RuleAddPriorityOption ruleAddPriorityOption) => this.inner.AddRuleAsync(rule, ruleAddPriorityOption);

        public Task<OperationResult> CreateConditionAsync(string name, DataTypes dataType) => this.inner.CreateConditionAsync(name, dataType);

        public Task<OperationResult> CreateRulesetAsync(string ruleset) => this.inner.CreateRulesetAsync(ruleset);

        public Task<OperationResult> DeactivateRuleAsync(Rule rule) => this.inner.DeactivateRuleAsync(rule);

        public Task<IReadOnlyDictionary<string, Condition>> GetConditionsAsync() => this.inner.GetConditionsAsync();

        public Task<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync() => this.inner.GetRulesetsAsync();

        public Task<IReadOnlyCollection<string>> GetUniqueConditionsAsync(string ruleset, DateTime dateBegin, DateTime dateEnd)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<IReadOnlyCollection<Rule>> MatchManyAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<Rule> MatchOneAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<OperationResult> ReorderRulesAsync(string ruleset, IReadOnlyList<string> ruleNames) => this.inner.ReorderRulesAsync(ruleset, ruleNames);

        public Task<IReadOnlyCollection<Rule>> SearchAsync(SearchArgs<string, string> searchArgs)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<OperationResult> UpdateRuleAsync(Rule rule) => this.inner.UpdateRuleAsync(rule);
    }
}
