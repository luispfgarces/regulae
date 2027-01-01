namespace Regulae.WebUI.Export
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Services;
    using Regulae.WebUI.ViewModels;

    /// <summary>
    /// Exports from an instance as the current user, leaving out every ruleset they can't export.
    /// </summary>
    internal static class AuthorizedRulesEngineInstanceExportExtensions
    {
        /// <summary>
        /// Checks if the user can export a whole ruleset, which takes reading all of its rules.
        /// </summary>
        public static async ValueTask<bool> CanExportRulesetAsync(this AuthorizedRulesEngineInstance instance, string ruleset)
            => await instance.IsAllowedAsync(WebUIActions.RulesRead, ruleset).ConfigureAwait(false)
                && await instance.IsAllowedAsync(WebUIActions.RulesExport, ruleset).ConfigureAwait(false);

        public static async Task<ExportDocument> ExportRulesetsAsync(
            this AuthorizedRulesEngineInstance instance,
            IEnumerable<string> rulesets,
            bool excludeInactiveRules)
        {
            var allowedRulesets = new List<string>();
            foreach (var ruleset in rulesets)
            {
                if (await instance.CanExportRulesetAsync(ruleset).ConfigureAwait(false))
                {
                    allowedRulesets.Add(ruleset);
                }
            }

            return await CreateBuilder(instance).BuildFromRulesetsAsync(allowedRulesets, excludeInactiveRules).ConfigureAwait(false);
        }

        /// <summary>
        /// Exports rules that the user already found, so only the export itself is checked.
        /// </summary>
        public static async Task<ExportDocument> ExportSearchAsync(this AuthorizedRulesEngineInstance instance, IReadOnlyCollection<RuleViewModel> rules)
        {
            var allowedRulesets = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ruleset in rules.Select(r => r.Ruleset).Distinct(StringComparer.Ordinal))
            {
                if (await instance.IsAllowedAsync(WebUIActions.RulesExport, ruleset).ConfigureAwait(false))
                {
                    allowedRulesets.Add(ruleset);
                }
            }

            return await CreateBuilder(instance).BuildFromSearchAsync(rules.Where(r => allowedRulesets.Contains(r.Ruleset))).ConfigureAwait(false);
        }

        /// <summary>
        /// Checks if there is any ruleset that the user can export.
        /// </summary>
        public static async Task<bool> CanExportAnyRulesetAsync(this AuthorizedRulesEngineInstance instance)
        {
            var rulesets = await instance.RulesEngine.GetRulesetsAsync().ConfigureAwait(false);
            foreach (var ruleset in rulesets.Keys)
            {
                if (await instance.CanExportRulesetAsync(ruleset).ConfigureAwait(false))
                {
                    return true;
                }
            }

            return false;
        }

        public static async Task<IReadOnlyList<ExportRulesetOption>> GetExportRulesetOptionsAsync(this AuthorizedRulesEngineInstance instance)
        {
            var options = new List<ExportRulesetOption>();
            var rulesets = await instance.RulesEngine.GetRulesetsAsync().ConfigureAwait(false);
            foreach (var ruleset in rulesets.Keys.Order(StringComparer.Ordinal))
            {
                var canExport = await instance.CanExportRulesetAsync(ruleset).ConfigureAwait(false);
                IReadOnlyCollection<Rule> rules = canExport ? await instance.RulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue)).ConfigureAwait(false) : [];
                var activeRulesCount = rules.Count(r => r.Active);
                options.Add(new ExportRulesetOption
                {
                    ActiveRulesCount = activeRulesCount,
                    CanExport = canExport,
                    InactiveRulesCount = rules.Count - activeRulesCount,
                    Name = ruleset,
                });
            }

            return options;
        }

        private static ExportDocumentBuilder CreateBuilder(AuthorizedRulesEngineInstance instance)
            => new ExportDocumentBuilder(instance.RulesEngine, instance.Name, TimeProvider.System);
    }
}
