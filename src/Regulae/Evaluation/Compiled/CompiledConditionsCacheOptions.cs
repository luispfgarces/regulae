namespace Regulae.Evaluation.Compiled
{
    /// <summary>
    /// Options for the <see cref="CompiledConditionsCache"/>.
    /// </summary>
    internal sealed class CompiledConditionsCacheOptions
    {
        /// <summary>
        /// Gets or sets the maximum number of condition trees kept by content (tier 2). When
        /// <c>null</c>, the limit is computed from the memory available to the process.
        /// </summary>
        public int? MaxEntries { get; set; }
    }
}
