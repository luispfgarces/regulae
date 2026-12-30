namespace Regulae
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A set of changes to the rules of a ruleset that belong together. A data source must save all
    /// of them or none of them, whenever the underlying database is able to.
    /// </summary>
    public sealed class RulesBatch
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RulesBatch"/> class.
        /// </summary>
        /// <param name="ruleset">The ruleset all the changes belong to.</param>
        /// <param name="rulesToAdd">The new rules.</param>
        /// <param name="rulesToUpdate">The updated rules.</param>
        /// <param name="priorityChanges">The new priorities, by name of the existent rule.</param>
        public RulesBatch(
            string ruleset,
            IReadOnlyCollection<Rule> rulesToAdd,
            IReadOnlyCollection<Rule> rulesToUpdate,
            IReadOnlyDictionary<string, int> priorityChanges)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ruleset);
            ArgumentNullException.ThrowIfNull(rulesToAdd);
            ArgumentNullException.ThrowIfNull(rulesToUpdate);
            ArgumentNullException.ThrowIfNull(priorityChanges);

            this.Ruleset = ruleset;
            this.RulesToAdd = rulesToAdd;
            this.RulesToUpdate = rulesToUpdate;
            this.PriorityChanges = priorityChanges;
        }

        /// <summary>
        /// Gets the new priorities of existent rules, by rule name. It has every priority that
        /// changes, including the ones of rules that are also in <see cref="RulesToUpdate"/>, so
        /// that a data source can apply all of them in a single statement.
        /// </summary>
        public IReadOnlyDictionary<string, int> PriorityChanges { get; }

        /// <summary>
        /// Gets the ruleset all the changes belong to.
        /// </summary>
        public string Ruleset { get; }

        /// <summary>
        /// Gets the new rules, with their final priorities.
        /// </summary>
        public IReadOnlyCollection<Rule> RulesToAdd { get; }

        /// <summary>
        /// Gets the updated rules, identified by name, with their final priorities. Compared to the
        /// stored rule, only <see cref="Rule.Active"/>, <see cref="Rule.DateEnd"/> and <see
        /// cref="Rule.Priority"/> may be different. Rules that only shift because another one was
        /// added or moved are not included.
        /// </summary>
        public IReadOnlyCollection<Rule> RulesToUpdate { get; }
    }
}
