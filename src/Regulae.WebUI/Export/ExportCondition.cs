namespace Regulae.WebUI.Export
{
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal sealed class ExportCondition
    {
        public string Name { get; init; }

        public string DataType { get; init; }
    }
}
