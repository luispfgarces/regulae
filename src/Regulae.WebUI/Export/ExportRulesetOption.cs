namespace Regulae.WebUI.Export
{
    using System.Diagnostics.CodeAnalysis;

    /// <summary>
    /// A ruleset that the user can see when choosing what to export.
    /// </summary>
    [ExcludeFromCodeCoverage]
    internal sealed class ExportRulesetOption
    {
        public int ActiveRulesCount { get; init; }

        public bool CanExport { get; init; }

        public int InactiveRulesCount { get; init; }

        public string Name { get; init; }
    }
}
