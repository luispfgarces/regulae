namespace Regulae.WebUI.Export
{
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal sealed class ExportValueConditionNode : ExportConditionNode
    {
        public string Condition { get; init; }

        public string DataType { get; init; }

        public object Operand { get; init; }

        public string Operator { get; init; }
    }
}
