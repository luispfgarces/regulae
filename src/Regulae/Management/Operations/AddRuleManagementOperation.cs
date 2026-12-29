namespace Regulae.Management.Operations
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Management;

    internal sealed class AddRuleManagementOperation : IManagementOperation
    {
        private readonly Rule rule;
        private readonly RulesBatchBuilder rulesBatchBuilder;

        public AddRuleManagementOperation(RulesBatchBuilder rulesBatchBuilder, Rule rule)
        {
            this.rulesBatchBuilder = rulesBatchBuilder;
            this.rule = rule;
        }

        public ValueTask<IEnumerable<Rule>> ApplyAsync(IEnumerable<Rule> rules)
        {
            this.rulesBatchBuilder.AddRule(this.rule);

            var rulesResult = new List<Rule>(rules) { this.rule };

            return new ValueTask<IEnumerable<Rule>>(rulesResult);
        }
    }
}