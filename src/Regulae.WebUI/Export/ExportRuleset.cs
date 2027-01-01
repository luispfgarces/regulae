namespace Regulae.WebUI.Export
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal sealed class ExportRuleset
    {
        public string Name { get; init; }

        public DateTime? Creation { get; init; }

        public IReadOnlyList<ExportRule> Rules { get; init; }
    }
}
