namespace Regulae.Management.Operations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Management;

    internal sealed class SetRuleForUpdateManagementOperation : IManagementOperation
    {
        private readonly RulesBatchBuilder rulesBatchBuilder;
        private readonly Rule updatedRule;

        public SetRuleForUpdateManagementOperation(RulesBatchBuilder rulesBatchBuilder, Rule updatedRule)
        {
            this.rulesBatchBuilder = rulesBatchBuilder;
            this.updatedRule = updatedRule;
        }

        public ValueTask<IEnumerable<Rule>> ApplyAsync(IEnumerable<Rule> rules)
        {
            var result = new List<Rule>(rules);

            var existentRule = result.Find(r => string.Equals(r.Name, this.updatedRule.Name, StringComparison.Ordinal))!;
            var ruleToSave = existentRule.WithUpdatesFrom(this.updatedRule);
            this.rulesBatchBuilder.UpdateRule(ruleToSave);

            _ = result.Remove(existentRule);
            result.Add(ruleToSave);

            return new ValueTask<IEnumerable<Rule>>(result.AsEnumerable());
        }
    }
}