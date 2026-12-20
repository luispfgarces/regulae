namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Maps the configuration names of <see cref="WebUIActions"/> (such as <c>Rules.Match</c>) to their values.
    /// </summary>
    public static class WebUIActionNames
    {
        private static readonly Dictionary<string, WebUIActions> actionsByName = new(StringComparer.OrdinalIgnoreCase)
        {
            { "*", WebUIActions.All },
            { "Instance.View", WebUIActions.InstanceView },
            { "Instance.ViewOptions", WebUIActions.InstanceViewOptions },
            { "Rulesets.List", WebUIActions.RulesetsList },
            { "Rules.Read", WebUIActions.RulesRead },
            { "Rules.Search", WebUIActions.RulesSearch },
            { "Rules.Match", WebUIActions.RulesMatch },
            { "Rules.Export", WebUIActions.RulesExport },
            { "Rql.Use", WebUIActions.RqlUse },
            { "Rules.Create", WebUIActions.RulesCreate },
            { "Rules.Update", WebUIActions.RulesUpdate },
            { "Rules.Activate", WebUIActions.RulesActivate },
            { "Rules.Import", WebUIActions.RulesImport },
            { "Rulesets.Create", WebUIActions.RulesetsCreate },
            { "Conditions.Create", WebUIActions.ConditionsCreate },
            { "Instance.Admin", WebUIActions.InstanceAdmin },
            { "Rules.ReadOnly", WebUIActions.ReadOnly },
        };

        /// <summary>
        /// Gets the configuration names that are recognized.
        /// </summary>
        public static IEnumerable<string> KnownNames => actionsByName.Keys;

        /// <summary>
        /// Tries to get the action (or set of actions) configured by a name, ignoring case.
        /// </summary>
        /// <param name="name">The name, such as <c>Rules.Match</c> or <c>*</c>.</param>
        /// <param name="actions">The actions, when the name is known.</param>
        /// <returns><c>true</c> when the name is known; otherwise, <c>false</c>.</returns>
        public static bool TryParse(string name, out WebUIActions actions)
        {
            if (name is not null && actionsByName.TryGetValue(name.Trim(), out actions))
            {
                return true;
            }

            actions = WebUIActions.None;
            return false;
        }
    }
}
