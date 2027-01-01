namespace Regulae.WebUI.Export
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.WebUI.Services;
    using Regulae.WebUI.ViewModels;

    /// <summary>
    /// Builds the exported file from a rules engine. It doesn't check permissions, see
    /// <see cref="AuthorizedRulesEngineInstanceExportExtensions"/>.
    /// </summary>
    internal sealed class ExportDocumentBuilder
    {
        private readonly string instanceName;
        private readonly IRulesEngine rulesEngine;
        private readonly TimeProvider timeProvider;

        public ExportDocumentBuilder(IRulesEngine rulesEngine, string instanceName, TimeProvider timeProvider)
        {
            this.rulesEngine = rulesEngine ?? throw new ArgumentNullException(nameof(rulesEngine));
            this.instanceName = instanceName;
            this.timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        }

        /// <summary>
        /// Builds a file with all the rules of the given rulesets. Rulesets that don't exist are left out.
        /// </summary>
        public async Task<ExportDocument> BuildFromRulesetsAsync(IEnumerable<string> rulesetNames, bool excludeInactiveRules)
        {
            ArgumentNullException.ThrowIfNull(rulesetNames);

            var existentRulesets = await this.rulesEngine.GetRulesetsAsync().ConfigureAwait(false);
            var exportRulesets = new List<ExportRuleset>();
            foreach (var rulesetName in rulesetNames.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                if (!existentRulesets.TryGetValue(rulesetName, out var ruleset))
                {
                    continue;
                }

                var searchArgs = excludeInactiveRules
                    ? new SearchArgs<string, string>(rulesetName, DateTime.MinValue, DateTime.MaxValue, active: true)
                    : new SearchArgs<string, string>(rulesetName, DateTime.MinValue, DateTime.MaxValue);
                var rules = await this.rulesEngine.SearchAsync(searchArgs).ConfigureAwait(false);
                exportRulesets.Add(new ExportRuleset
                {
                    Creation = ruleset.Creation,
                    Name = ruleset.Name,
                    Rules = rules.OrderBy(r => r.Priority)
                        .Select(r => r.ToViewModel().ToExportRule())
                        .ToList(),
                });
            }

            // Conditions that no rule uses are only known to matter when everything is exported.
            var includeUnusedConditions = exportRulesets.Count == existentRulesets.Count;
            return await this.BuildAsync(ExportScopes.Rulesets, exportRulesets, includeUnusedConditions, excludeInactiveRules).ConfigureAwait(false);
        }

        /// <summary>
        /// Builds a file with the given rules, the result of a search.
        /// </summary>
        public async Task<ExportDocument> BuildFromSearchAsync(IEnumerable<RuleViewModel> rules)
        {
            ArgumentNullException.ThrowIfNull(rules);

            var existentRulesets = await this.rulesEngine.GetRulesetsAsync().ConfigureAwait(false);

            // Several RQL statements can return the same rule.
            var exportRulesets = rules.GroupBy(r => r.Ruleset, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new ExportRuleset
                {
                    Creation = existentRulesets.TryGetValue(g.Key, out var ruleset) ? ruleset.Creation : null,
                    Name = g.Key,
                    Rules = g.DistinctBy(r => r.Name, StringComparer.Ordinal)
                        .OrderBy(r => r.Priority)
                        .Select(r => r.ToExportRule())
                        .ToList(),
                })
                .ToList();

            return await this.BuildAsync(ExportScopes.Search, exportRulesets, includeUnusedConditions: false, excludesInactiveRules: null).ConfigureAwait(false);
        }

        private static void AddUsedConditions(ExportConditionNode conditionNode, ISet<string> usedConditions)
        {
            switch (conditionNode)
            {
                case ExportValueConditionNode valueConditionNode:
                    usedConditions.Add(valueConditionNode.Condition);
                    break;

                case ExportComposedConditionNode composedConditionNode:
                    foreach (var child in composedConditionNode.ChildConditionNodes)
                    {
                        AddUsedConditions(child, usedConditions);
                    }

                    break;
            }
        }

        private async Task<ExportDocument> BuildAsync(
            ExportScopes scope,
            IReadOnlyList<ExportRuleset> rulesets,
            bool includeUnusedConditions,
            bool? excludesInactiveRules)
        {
            var usedConditions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rule in rulesets.SelectMany(r => r.Rules))
            {
                AddUsedConditions(rule.RootCondition, usedConditions);
            }

            var conditions = await this.rulesEngine.GetConditionsAsync().ConfigureAwait(false);
            return new ExportDocument
            {
                Conditions = conditions.Values.Where(c => includeUnusedConditions || usedConditions.Contains(c.Name))
                    .OrderBy(c => c.Name, StringComparer.Ordinal)
                    .Select(c => new ExportCondition { DataType = c.DataType.ToString(), Name = c.Name })
                    .ToList(),
                ExcludesInactiveRules = excludesInactiveRules,
                ExportedAt = this.timeProvider.GetUtcNow().UtcDateTime,
                Instance = new ExportInstance
                {
                    Name = this.instanceName,
                    PriorityCriteria = this.rulesEngine.Options.PriorityCriteria,
                },
                Rulesets = rulesets,
                Scope = scope,
            };
        }
    }
}
