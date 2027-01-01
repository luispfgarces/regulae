namespace Regulae.WebUI.Export
{
    using System;
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal sealed class ExportRule
    {
        public bool Active { get; init; }

        public object Content { get; init; }

        public DateTime DateBegin { get; init; }

        public DateTime? DateEnd { get; init; }

        public string Name { get; init; }

        public int Priority { get; init; }

        public ExportConditionNode RootCondition { get; init; }
    }
}
