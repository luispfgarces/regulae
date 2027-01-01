namespace Regulae.WebUI.Export
{
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal sealed class ExportComposedConditionNode : ExportConditionNode
    {
        public IReadOnlyList<ExportConditionNode> ChildConditionNodes { get; init; }
    }
}
