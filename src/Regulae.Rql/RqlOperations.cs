namespace Regulae.Rql
{
    /// <summary>
    /// The RQL operations that can be authorized through an <see cref="IRqlAuthorizer"/>.
    /// </summary>
    public enum RqlOperations
    {
        /// <summary>
        /// No operation. Never authorized.
        /// </summary>
        None = 0,

        /// <summary>
        /// Seeing that a ruleset exists (used to resolve ruleset names and suggest them).
        /// </summary>
        ListRuleset = 1,

        /// <summary>
        /// Matching one or all rules of a ruleset (<c>MATCH ONE RULE</c> and <c>MATCH ALL RULES</c>).
        /// </summary>
        MatchRules = 2,

        /// <summary>
        /// Searching rules of a ruleset (<c>SEARCH RULES</c>).
        /// </summary>
        SearchRules = 3,

        /// <summary>
        /// Reading the unique conditions used by the rules of a ruleset (used for condition suggestions).
        /// </summary>
        ReadConditions = 4,
    }
}
