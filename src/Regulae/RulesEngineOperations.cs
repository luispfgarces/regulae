namespace Regulae
{
    /// <summary>
    /// The rules engine operations that can be authorized through an <see cref="IRulesEngineAuthorizer"/>.
    /// Every operation applies to one ruleset.
    /// </summary>
    public enum RulesEngineOperations
    {
        /// <summary>
        /// No operation. Never authorized.
        /// </summary>
        None = 0,

        /// <summary>
        /// Seeing that a ruleset exists, for example to list rulesets or resolve a ruleset name.
        /// </summary>
        ListRulesets = 1,

        /// <summary>
        /// Matching one or all rules of a ruleset.
        /// </summary>
        MatchRules = 2,

        /// <summary>
        /// Searching the rules of a ruleset by conditions.
        /// </summary>
        SearchRules = 3,

        /// <summary>
        /// Reading the unique conditions used by the rules of a ruleset. Hosts usually allow it to anyone
        /// who may read, search or match the ruleset's rules, since those need the condition names as input.
        /// </summary>
        ReadUniqueConditions = 4,

        /// <summary>
        /// Reading all the rules of a ruleset, without search conditions.
        /// </summary>
        ReadRules = 5,

        /// <summary>
        /// Adding rules to a ruleset.
        /// </summary>
        AddRules = 6,

        /// <summary>
        /// Updating the rules of a ruleset.
        /// </summary>
        UpdateRules = 7,

        /// <summary>
        /// Activating and deactivating the rules of a ruleset.
        /// </summary>
        ActivateRules = 8,

        /// <summary>
        /// Creating a ruleset.
        /// </summary>
        CreateRuleset = 9,
    }
}
