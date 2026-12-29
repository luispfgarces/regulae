namespace Regulae.Management.Operations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Management;

    internal sealed class ReOrganizePrioritiesManagementOperation : IManagementOperation
    {
        private int priorityMoveFactor;
        private readonly RulesBatchBuilder rulesBatchBuilder;
        private readonly Rule? updatedRule;

        public ReOrganizePrioritiesManagementOperation(RulesBatchBuilder rulesBatchBuilder, int priorityMoveFactor)
        {
            this.rulesBatchBuilder = rulesBatchBuilder;
            this.priorityMoveFactor = priorityMoveFactor;
            this.updatedRule = null;
        }

        public ReOrganizePrioritiesManagementOperation(RulesBatchBuilder rulesBatchBuilder, Rule updatedRule)
        {
            this.rulesBatchBuilder = rulesBatchBuilder;
            this.priorityMoveFactor = 0;
            this.updatedRule = updatedRule;
        }

        public ValueTask<IEnumerable<Rule>> ApplyAsync(IEnumerable<Rule> rules)
        {
            if (this.updatedRule is not null)
            {
                var existentRule = rules.First(r => string.Equals(r.Name, this.updatedRule.Name, StringComparison.Ordinal));
                this.priorityMoveFactor = this.updatedRule.Priority switch
                {
                    int p when p > existentRule.Priority => -1,
                    int p when p < existentRule.Priority => 1,
                    _ => 0,
                };
            }

            if (this.priorityMoveFactor != 0)
            {
                // Rules are materialized, as filters by priority would otherwise be applied again to
                // the changed priorities.
                var reorganizedRules = rules.ToList();
                foreach (var rule in reorganizedRules)
                {
                    var isUpdatedRule = this.updatedRule is not null && string.Equals(rule.Name, this.updatedRule.Name, StringComparison.Ordinal);
                    rule.Priority = isUpdatedRule ? this.updatedRule!.Priority : rule.Priority + this.priorityMoveFactor;
                    this.rulesBatchBuilder.ChangePriority(rule.Name, rule.Priority);
                }

                return new ValueTask<IEnumerable<Rule>>(reorganizedRules);
            }

            return new ValueTask<IEnumerable<Rule>>(rules);
        }
    }
}