namespace Regulae.WebUI.Authorization
{
    using System;

    /// <summary>
    /// The actions a user can be allowed to perform on the Web UI. Instance scoped actions apply to a
    /// whole rules engine instance; ruleset scoped actions apply to one ruleset of an instance.
    /// </summary>
    [Flags]
    public enum WebUIActions
    {
        /// <summary>
        /// No action.
        /// </summary>
        None = 0,

        /// <summary>
        /// Instance scope. Seeing that the instance exists, selecting it and reading its conditions. Configured as <c>Instance.View</c>.
        /// </summary>
        InstanceView = 1 << 0,

        /// <summary>
        /// Instance scope. Reading the rules engine options. Configured as <c>Instance.ViewOptions</c>.
        /// </summary>
        InstanceViewOptions = 1 << 1,

        /// <summary>
        /// Ruleset scope. Seeing the ruleset's name and that it exists. Configured as <c>Rulesets.List</c>.
        /// </summary>
        RulesetsList = 1 << 2,

        /// <summary>
        /// Ruleset scope. Browsing all rules of the ruleset without filters. Configured as <c>Rules.Read</c>.
        /// </summary>
        RulesRead = 1 << 3,

        /// <summary>
        /// Ruleset scope. Searching rules by date range and conditions. Configured as <c>Rules.Search</c>.
        /// </summary>
        RulesSearch = 1 << 4,

        /// <summary>
        /// Ruleset scope. Matching one or all rules for given conditions and date. Configured as <c>Rules.Match</c>.
        /// </summary>
        RulesMatch = 1 << 5,

        /// <summary>
        /// Ruleset scope. Downloading rules; the action that found them is also needed. Configured as <c>Rules.Export</c>.
        /// </summary>
        RulesExport = 1 << 6,

        /// <summary>
        /// Instance scope. Using the RQL terminal and RQL search; each statement is still checked. Configured as <c>Rql.Use</c>.
        /// </summary>
        RqlUse = 1 << 7,

        /// <summary>
        /// Ruleset scope, reserved for future use. Adding rules. Configured as <c>Rules.Create</c>.
        /// </summary>
        RulesCreate = 1 << 8,

        /// <summary>
        /// Ruleset scope. Changing the priority and date end of rules, when the Web UI allows changes. Reading the rules is also needed. Configured as <c>Rules.Update</c>.
        /// </summary>
        RulesUpdate = 1 << 9,

        /// <summary>
        /// Ruleset scope. Activating and deactivating rules, when the Web UI allows changes. Reading the rules is also needed. Configured as <c>Rules.Activate</c>.
        /// </summary>
        RulesActivate = 1 << 10,

        /// <summary>
        /// Ruleset scope, reserved for future use. Importing rules. Configured as <c>Rules.Import</c>.
        /// </summary>
        RulesImport = 1 << 11,

        /// <summary>
        /// Instance scope. Creating rulesets, when the Web UI allows changes. Configured as <c>Rulesets.Create</c>.
        /// </summary>
        RulesetsCreate = 1 << 12,

        /// <summary>
        /// Instance scope, reserved for future use. Creating conditions. Configured as <c>Conditions.Create</c>.
        /// </summary>
        ConditionsCreate = 1 << 13,

        /// <summary>
        /// Instance scope, reserved for future use. Changing the rules engine options. Configured as <c>Instance.Admin</c>.
        /// </summary>
        InstanceAdmin = 1 << 14,

        /// <summary>
        /// Every read-only action: view the instance, list rulesets, read, search and match rules, and use RQL.
        /// Configured as <c>Rules.ReadOnly</c>.
        /// </summary>
        ReadOnly = InstanceView | RulesetsList | RulesRead | RulesSearch | RulesMatch | RqlUse,

        /// <summary>
        /// Every action, including the ones reserved for future use. Configured as <c>*</c>.
        /// </summary>
        All = InstanceView | InstanceViewOptions | RulesetsList | RulesRead | RulesSearch | RulesMatch | RulesExport | RqlUse
            | RulesCreate | RulesUpdate | RulesActivate | RulesImport | RulesetsCreate | ConditionsCreate | InstanceAdmin,
    }
}
