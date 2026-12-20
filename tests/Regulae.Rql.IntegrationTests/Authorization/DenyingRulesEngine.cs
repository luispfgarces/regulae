namespace Regulae.Rql.IntegrationTests.Authorization
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Regulae;

    /// <summary>
    /// A rules engine that lists rulesets but denies matching and searching, simulating an
    /// authorizing wrapper reached without a prior permission check.
    /// </summary>
    internal sealed class DenyingRulesEngine : IRulesEngine
    {
        private readonly IRulesEngine inner;

        public DenyingRulesEngine(IRulesEngine inner)
        {
            this.inner = inner;
        }

        public IRulesEngineOptions Options => this.inner.Options;

        public Task<OperationResult> ActivateRuleAsync(Rule rule) => throw new NotSupportedException();

        public Task<OperationResult> AddRuleAsync(Rule rule, RuleAddPriorityOption ruleAddPriorityOption) => throw new NotSupportedException();

        public Task<OperationResult> CreateConditionAsync(string name, DataTypes dataType) => throw new NotSupportedException();

        public Task<OperationResult> CreateRulesetAsync(string ruleset) => throw new NotSupportedException();

        public Task<OperationResult> DeactivateRuleAsync(Rule rule) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, Condition>> GetConditionsAsync() => this.inner.GetConditionsAsync();

        public Task<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync() => this.inner.GetRulesetsAsync();

        public Task<IReadOnlyCollection<string>> GetUniqueConditionsAsync(string ruleset, DateTime dateBegin, DateTime dateEnd)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<IReadOnlyCollection<Rule>> MatchManyAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<Rule> MatchOneAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<IReadOnlyCollection<Rule>> SearchAsync(SearchArgs<string, string> searchArgs)
            => throw new UnauthorizedAccessException("denied by test");

        public Task<OperationResult> UpdateRuleAsync(Rule rule) => throw new NotSupportedException();
    }
}
