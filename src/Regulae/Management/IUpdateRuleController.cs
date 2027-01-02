namespace Regulae.Management
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    internal interface IUpdateRuleController
    {
        ValueTask<OperationResult> ReorderRulesAsync(string ruleset, IReadOnlyList<string> ruleNames);
        ValueTask<OperationResult> UpdateRuleAsync(Rule rule);
        ValueTask<OperationResult> ValidateUpdateRuleAsync(Rule rule);
    }
}
