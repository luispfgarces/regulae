namespace Regulae.Management
{
    using System;
    using System.Collections.Generic;
    using Regulae;

    /// <summary>
    /// Collects the changes made by management operations, to save them together.
    /// </summary>
    internal sealed class RulesBatchBuilder
    {
        private readonly Dictionary<string, int> priorityChanges = new(StringComparer.Ordinal);
        private readonly string ruleset;
        private readonly List<Rule> rulesToAdd = [];
        private readonly List<Rule> rulesToUpdate = [];

        public RulesBatchBuilder(string ruleset)
        {
            this.ruleset = ruleset;
        }

        public void AddRule(Rule rule) => this.rulesToAdd.Add(rule);

        public RulesBatch Build() => new(this.ruleset, this.rulesToAdd, this.rulesToUpdate, this.priorityChanges);

        public void ChangePriority(string ruleName, int priority) => this.priorityChanges[ruleName] = priority;

        public void UpdateRule(Rule rule) => this.rulesToUpdate.Add(rule);
    }
}
