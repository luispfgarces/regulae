namespace Regulae.WebUI.Export
{
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal abstract class ExportConditionNode
    {
        public string LogicalOperator { get; init; }
    }
}
