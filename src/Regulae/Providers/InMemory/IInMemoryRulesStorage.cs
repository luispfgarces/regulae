namespace Regulae.Providers.InMemory
{
    using System.Collections.Generic;
    using Regulae.Providers.InMemory.DataModel;

    internal interface IInMemoryRulesStorage
    {
        void CreateCondition(string name, DataTypes dataType);

        void CreateRuleset(string name);

        IReadOnlyCollection<RuleDataModel> GetAllRules();

        IReadOnlyDictionary<string, ConditionDataModel> GetConditions();

        IReadOnlyCollection<RuleDataModel> GetRulesBy(string ruleset);

        IReadOnlyCollection<RulesetDataModel> GetRulesets();

        void SaveRules(
            string ruleset,
            IReadOnlyDictionary<string, int> priorityChanges,
            IReadOnlyCollection<RuleDataModel> rulesToUpdate,
            IReadOnlyCollection<RuleDataModel> rulesToAdd);
    }
}