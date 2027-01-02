namespace Regulae.WebUI.Editing
{
    using System.Collections.Generic;
    using System.Linq;
    using Regulae.ConditionNodes;

    /// <summary>
    /// A group of the conditions editor.
    /// </summary>
    public sealed class ConditionGroupForm : ConditionNodeForm
    {
        private readonly List<ConditionNodeForm> children = [];

        /// <summary>
        /// Gets the rows and groups inside this group.
        /// </summary>
        public IReadOnlyList<ConditionNodeForm> Children => this.children;

        /// <summary>
        /// Gets or sets how the conditions of the group are combined.
        /// </summary>
        public LogicalOperators LogicalOperator { get; set; } = LogicalOperators.And;

        /// <summary>
        /// Adds an empty group.
        /// </summary>
        public ConditionGroupForm AddGroup()
        {
            var group = new ConditionGroupForm { LogicalOperator = this.LogicalOperator == LogicalOperators.And ? LogicalOperators.Or : LogicalOperators.And };
            this.children.Add(group);
            return group;
        }

        /// <summary>
        /// Adds an empty row.
        /// </summary>
        public ConditionValueForm AddValue()
        {
            var value = new ConditionValueForm();
            this.children.Add(value);
            return value;
        }

        /// <summary>
        /// Removes a row or a group.
        /// </summary>
        public void Remove(ConditionNodeForm child) => this.children.Remove(child);

        /// <inheritdoc/>
        public override IConditionNode ToConditionNode(ICollection<string> errors)
        {
            if (this.children.Count < 2)
            {
                errors.Add("A group needs at least two conditions.");
            }

            var nodes = this.children.Select(c => c.ToConditionNode(errors)).ToArray();
            return nodes.Length < 2 || nodes.Contains(null) ? null : new ComposedConditionNode(this.LogicalOperator, nodes);
        }

        /// <summary>
        /// Converts the whole input. The outer group may have no conditions, or just one.
        /// </summary>
        public IConditionNode ToRootConditionNode(ICollection<string> errors) => this.children.Count switch
        {
            0 => null,
            1 => this.children[0].ToConditionNode(errors),
            _ => this.ToConditionNode(errors),
        };
    }
}
