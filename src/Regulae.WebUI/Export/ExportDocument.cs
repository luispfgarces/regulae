namespace Regulae.WebUI.Export
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;

    /// <summary>
    /// The root of an exported JSON file. Any change to the structure of the file that could break
    /// whoever reads it must increase <see cref="CurrentFormatVersion"/>.
    /// </summary>
    [ExcludeFromCodeCoverage]
    internal sealed class ExportDocument
    {
        /// <summary>
        /// Version 1 was a flat list of rules, with no version number on it.
        /// </summary>
        public const int CurrentFormatVersion = 2;

        public int FormatVersion { get; init; } = CurrentFormatVersion;

        public DateTime ExportedAt { get; init; }

        public ExportScopes Scope { get; init; }

        /// <summary>
        /// Gets if inactive rules were left out of whole rulesets. Not set on a search.
        /// </summary>
        public bool? ExcludesInactiveRules { get; init; }

        public ExportInstance Instance { get; init; }

        public IReadOnlyList<ExportCondition> Conditions { get; init; }

        public IReadOnlyList<ExportRuleset> Rulesets { get; init; }
    }
}
