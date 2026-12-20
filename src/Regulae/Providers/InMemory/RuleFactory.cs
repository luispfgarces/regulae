namespace Regulae.Providers.InMemory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using Regulae;
    using Regulae.ConditionNodes;
    using Regulae.Core;
    using Regulae.Providers.InMemory.DataModel;

    internal sealed class RuleFactory : IRuleFactory
    {
        public Rule CreateRule(RuleDataModel ruleDataModel)
        {
            ArgumentNullException.ThrowIfNull(ruleDataModel);

            var contentContainer = new ObjectContentContainer(ruleDataModel.Content);

            return new Rule(ruleDataModel.Name, ruleDataModel.Ruleset, ruleDataModel.DateBegin, ruleDataModel.DateEnd, contentContainer)
            {
                Active = ruleDataModel.Active,
                Priority = ruleDataModel.Priority,
                RootCondition = ruleDataModel.RootCondition is { } ? ConvertConditionNode(ruleDataModel.RootCondition) : null!,
            };
        }

        public RuleDataModel CreateRule(Rule rule)
        {
            ArgumentNullException.ThrowIfNull(rule);

            var content = rule.ContentContainer.GetContentAs<object>();

            var ruleDataModel = new RuleDataModel
            {
                Content = content,
                Ruleset = rule.Ruleset,
                DateBegin = rule.DateBegin,
                DateEnd = rule.DateEnd,
                Name = rule.Name,
                Priority = rule.Priority,
                Active = rule.Active,
                RootCondition = rule.RootCondition is { } ? ConvertConditionNode(rule.RootCondition) : null!,
            };

            return ruleDataModel;
        }

        private static IConditionNode ConvertConditionNode(ConditionNodeDataModel conditionNodeDataModel)
        {
            if (conditionNodeDataModel.LogicalOperator == LogicalOperators.Eval)
            {
                return CreateValueConditionNode((ValueConditionNodeDataModel)conditionNodeDataModel);
            }

            var composedConditionNodeDataModel = (ComposedConditionNodeDataModel)conditionNodeDataModel;
            var childConditionNodeDataModels = composedConditionNodeDataModel.ChildConditionNodes;
            var count = childConditionNodeDataModels.Length;
            var childConditionNodes = new IConditionNode[count];

            for (var i = 0; i < count; i++)
            {
                childConditionNodes[i] = ConvertConditionNode(childConditionNodeDataModels[i]);
            }

            return new ComposedConditionNode(
                composedConditionNodeDataModel.LogicalOperator,
                childConditionNodes,
                new PropertiesDictionary(conditionNodeDataModel.Properties));
        }

        private static PropertiesDictionary FilterProperties(IDictionary<string, object> source)
        {
            // Properties with the compilation prefix were used by older versions to keep compiled
            // conditions, and are not stored.
            var properties = new PropertiesDictionary(Math.Max(1, source.Count));
            foreach (var property in source)
            {
                if (!property.Key.StartsWith(ConditionNodeProperties.CompilationProperties.Prefix, StringComparison.Ordinal))
                {
                    properties[property.Key] = property.Value;
                }
            }

            return properties;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ValueConditionNodeDataModel ConvertValueConditionNode(ValueConditionNode valueConditionNode)
        {
            return new ValueConditionNodeDataModel
            {
                Condition = valueConditionNode.Condition,
                LogicalOperator = LogicalOperators.Eval,
                RightOperand = valueConditionNode.RightOperand,
                Operator = valueConditionNode.Operator,
                Properties = FilterProperties(valueConditionNode.Properties),
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ValueConditionNode CreateValueConditionNode(ValueConditionNodeDataModel conditionNodeDataModel)
        {
            return new ValueConditionNode(
                conditionNodeDataModel.Condition!,
                conditionNodeDataModel.Operator,
                conditionNodeDataModel.RightOperand!,
                new PropertiesDictionary(conditionNodeDataModel.Properties));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ComposedConditionNodeDataModel ConvertComposedConditionNode(ComposedConditionNode composedConditionNode)
        {
            var conditionNodeDataModels = new ConditionNodeDataModel[composedConditionNode.ChildConditionNodes.Count()];
            var i = 0;

            foreach (var child in composedConditionNode.ChildConditionNodes)
            {
                conditionNodeDataModels[i++] = ConvertConditionNode(child);
            }

            return new ComposedConditionNodeDataModel
            {
                ChildConditionNodes = conditionNodeDataModels,
                LogicalOperator = composedConditionNode.LogicalOperator,
                Properties = FilterProperties(composedConditionNode.Properties),
            };
        }

        private ConditionNodeDataModel ConvertConditionNode(IConditionNode conditionNode)
        {
            if (conditionNode.LogicalOperator == LogicalOperators.Eval)
            {
                return ConvertValueConditionNode((ValueConditionNode)conditionNode);
            }

            return ConvertComposedConditionNode((ComposedConditionNode)conditionNode);
        }
    }
}