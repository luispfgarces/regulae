namespace Regulae.Providers.InMemory
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using Regulae.Providers.InMemory.DataModel;

    internal sealed class InMemoryRulesStorage : IInMemoryRulesStorage
    {
        private readonly ConcurrentDictionary<string, ConditionDataModel> conditions;
        private readonly ConcurrentDictionary<string, RulesetDataModel> rulesets;
        private readonly ConcurrentDictionary<string, RuleDataModel[]> rulesetsRulesSnapshots;

        public InMemoryRulesStorage()
        {
            this.rulesetsRulesSnapshots = new ConcurrentDictionary<string, RuleDataModel[]>(StringComparer.Ordinal);
            this.conditions = new ConcurrentDictionary<string, ConditionDataModel>(StringComparer.Ordinal);
            this.rulesets = new ConcurrentDictionary<string, RulesetDataModel>(StringComparer.Ordinal);
        }

        public void CreateCondition(string condition, DataTypes dataType)
        {
            var conditionModel = new ConditionDataModel
            {
                Creation = DateTime.UtcNow,
                DataType = dataType,
                Name = condition,
            };

            if (!this.conditions.TryAdd(condition, conditionModel))
            {
                throw new InvalidOperationException($"Condition with name '{condition}' already exists.");
            }
        }

        public void CreateRuleset(string ruleset)
        {
            _ = this.rulesets.TryAdd(ruleset, new RulesetDataModel
            {
                Creation = DateTime.UtcNow,
                Name = ruleset,
                Rules = new List<RuleDataModel>(),
            });
        }

        public IReadOnlyCollection<RuleDataModel> GetAllRules()
            => this.rulesets.Keys.SelectMany(this.GetRulesBy).ToArray();

        public IReadOnlyDictionary<string, ConditionDataModel> GetConditions() => this.conditions;

        public IReadOnlyCollection<RuleDataModel> GetRulesBy(string ruleset)
        {
            // Returns an immutable snapshot of the ruleset rules. The same snapshot instance is
            // returned until the ruleset rules change, which allows consumers to cache data
            // derived from it.
            if (this.rulesetsRulesSnapshots.TryGetValue(ruleset, out var snapshot))
            {
                return snapshot;
            }

            var rules = this.GetRulesCollectionByRuleset(ruleset);

            lock (rules)
            {
                return this.rulesetsRulesSnapshots.GetOrAdd(ruleset, _ => rules.ToArray());
            }
        }

        public IReadOnlyCollection<RulesetDataModel> GetRulesets()
            => this.rulesets.Values.ToImmutableArray();

        public void SaveRules(
            string ruleset,
            IReadOnlyDictionary<string, int> priorityChanges,
            IReadOnlyCollection<RuleDataModel> rulesToUpdate,
            IReadOnlyCollection<RuleDataModel> rulesToAdd)
        {
            var rulesetRules = this.GetRulesCollectionByRuleset(ruleset);

            lock (rulesetRules)
            {
                // Changes are applied to a copy, so a failure leaves the ruleset as it was.
                var rulesByName = rulesetRules.ToDictionary(r => r.Name, StringComparer.Ordinal);

                foreach (var (name, priority) in priorityChanges)
                {
                    // Stored rules are shared with snapshots, so they are replaced instead of changed.
                    rulesByName[name] = GetExistentRule(rulesByName, name).WithPriority(priority);
                }

                foreach (var ruleDataModel in rulesToUpdate)
                {
                    _ = GetExistentRule(rulesByName, ruleDataModel.Name);
                    rulesByName[ruleDataModel.Name] = ruleDataModel;
                }

                EnsureNewPrioritiesAreFree(ruleset, rulesByName, priorityChanges, rulesToAdd);

                foreach (var ruleDataModel in rulesToAdd)
                {
                    if (!rulesByName.TryAdd(ruleDataModel.Name, ruleDataModel))
                    {
                        throw new InvalidOperationException($"Rule with name '{ruleDataModel.Name}' already exists.");
                    }
                }

                var savedRules = rulesByName.Values.OrderBy(r => r.Priority).ToArray();
                rulesetRules.Clear();
                rulesetRules.AddRange(savedRules);
                this.rulesetsRulesSnapshots[ruleset] = savedRules;
            }
        }

        private static void EnsureNewPrioritiesAreFree(
            string ruleset,
            Dictionary<string, RuleDataModel> rulesByName,
            IReadOnlyDictionary<string, int> priorityChanges,
            IReadOnlyCollection<RuleDataModel> rulesToAdd)
        {
            var newPriorities = priorityChanges.Values.Concat(rulesToAdd.Select(r => r.Priority)).ToHashSet();

            foreach (var rule in rulesByName.Values)
            {
                if (newPriorities.Contains(rule.Priority) && !priorityChanges.ContainsKey(rule.Name))
                {
                    throw new RulesConflictException($"Priority {rule.Priority} is already used by rule '{rule.Name}' of ruleset '{ruleset}'.");
                }
            }
        }

        private static RuleDataModel GetExistentRule(Dictionary<string, RuleDataModel> rulesByName, string name)
            => rulesByName.TryGetValue(name, out var ruleDataModel)
                ? ruleDataModel
                : throw new InvalidOperationException($"Rule with name '{name}' does not exist, no update can be done.");

        private List<RuleDataModel> GetRulesCollectionByRuleset(string ruleset)
        {
            if (this.rulesets.TryGetValue(ruleset, out var rulesetDataModel))
            {
                return rulesetDataModel.Rules;
            }

            throw new InvalidOperationException($"A ruleset with name '{ruleset}' does not exist.");
        }
    }
}