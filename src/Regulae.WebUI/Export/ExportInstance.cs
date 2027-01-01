namespace Regulae.WebUI.Export
{
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    internal sealed class ExportInstance
    {
        public string Name { get; init; }

        /// <summary>
        /// Gets how the priority numbers of the rules are read.
        /// </summary>
        public PriorityCriterias PriorityCriteria { get; init; }
    }
}
