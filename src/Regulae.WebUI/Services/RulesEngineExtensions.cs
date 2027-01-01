namespace Regulae.WebUI.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae;

    internal static class RulesEngineExtensions
    {
        /// <summary>
        /// Gets every rule of a ruleset, active and inactive, ordered by priority number. A single search
        /// returns either the active or the inactive rules, and only the active ones when not told which.
        /// </summary>
        public static async Task<IReadOnlyList<Rule>> GetAllRulesAsync(this IRulesEngine rulesEngine, string ruleset)
        {
            var activeRules = await rulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue, active: true)).ConfigureAwait(false);
            var inactiveRules = await rulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue, active: false)).ConfigureAwait(false);

            // A rule deactivated between the searches is in both results, and the inactive one is the latest.
            return inactiveRules.Concat(activeRules)
                .DistinctBy(r => r.Name, StringComparer.Ordinal)
                .OrderBy(r => r.Priority)
                .ToList();
        }
    }
}
