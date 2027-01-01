namespace Regulae.WebUI.Export
{
    /// <summary>
    /// What the rulesets of an exported file hold.
    /// </summary>
    internal enum ExportScopes
    {
        /// <summary>
        /// Whole rulesets.
        /// </summary>
        Rulesets = 1,

        /// <summary>
        /// The result of a search, which may be only some of the rules of each ruleset.
        /// </summary>
        Search = 2,
    }
}
