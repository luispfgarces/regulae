namespace Regulae.WebUI.Editing
{
    using System.Collections.Generic;
    using Regulae.ConditionNodes;

    /// <summary>
    /// A row or a group of the conditions editor.
    /// </summary>
    public abstract class ConditionNodeForm
    {
        /// <summary>
        /// Converts the input to a condition node, adding a message to <paramref name="errors"/> for each problem.
        /// </summary>
        /// <returns>the condition node, or <c>null</c> when there are errors.</returns>
        public abstract IConditionNode ToConditionNode(ICollection<string> errors);
    }
}
