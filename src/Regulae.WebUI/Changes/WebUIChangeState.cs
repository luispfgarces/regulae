namespace Regulae.WebUI.Changes
{
    using System.Collections.Generic;

    /// <summary>
    /// What a change applies to, before or after it. Only the property that fits the action is set.
    /// </summary>
    public sealed class WebUIChangeState
    {
        internal WebUIChangeState(Condition condition)
        {
            this.Condition = condition;
        }

        internal WebUIChangeState(Rule rule)
        {
            this.Rule = rule;
        }

        internal WebUIChangeState(IReadOnlyList<string> ruleNames)
        {
            this.RuleNames = ruleNames;
        }

        /// <summary>
        /// Gets the condition, when one is created.
        /// </summary>
        public Condition Condition { get; }

        /// <summary>
        /// Gets the rule, when one is created or updated.
        /// </summary>
        public Rule Rule { get; }

        /// <summary>
        /// Gets the names of the rules of the ruleset by priority number, when they are re-ordered.
        /// </summary>
        public IReadOnlyList<string> RuleNames { get; }
    }
}
