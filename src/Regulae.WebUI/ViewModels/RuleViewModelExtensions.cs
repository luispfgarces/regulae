namespace Regulae.WebUI.ViewModels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Regulae;
    using Regulae.ConditionNodes;
    using Regulae.WebUI.Export;
    using Regulae.WebUI.Services;

    internal static class RuleViewModelExtensions
    {
        public static ExportRule ToExportRule(this RuleViewModel ruleViewModel)
        {
            return new ExportRule
            {
                Active = ruleViewModel.Active,
                Content = ruleViewModel.Content,
                DateBegin = ruleViewModel.DateBegin,
                DateEnd = ruleViewModel.DateEnd,
                Name = ruleViewModel.Name,
                Priority = ruleViewModel.Priority,
                RootCondition = ruleViewModel.RootCondition?.ToExportConditionNode(),
            };
        }

        public static RuleViewModel ToViewModel(this Rule rule)
        {
            return new RuleViewModel
            {
                Active = rule.Active,
                Content = rule.ContentContainer.GetContentAs<object>(),
                DateBegin = rule.DateBegin,
                DateEnd = rule.DateEnd,
                Id = GuidGenerator.GenerateFromString(rule.Name),
                Name = rule.Name,
                Priority = rule.Priority,
                RootCondition = rule.RootCondition?.ToViewModel(),
                Ruleset = rule.Ruleset,
            };
        }

        private static ExportConditionNode ToExportConditionNode(this ConditionNodeViewModel rootCondition)
        {
            if (string.Equals(rootCondition.LogicalOperator, nameof(LogicalOperators.Eval), StringComparison.Ordinal))
            {
                var condition = rootCondition as ValueConditionNodeViewModel;

                return new ExportValueConditionNode
                {
                    Condition = condition.Condition,
                    DataType = condition.DataType.ToString(),
                    LogicalOperator = condition.LogicalOperator,
                    Operand = condition.RightOperand,
                    Operator = condition.Operator.ToString(),
                };
            }

            var composedConditionNode = rootCondition as ComposedConditionNodeViewModel;

            var conditionNodeDataModels = new List<ExportConditionNode>(composedConditionNode.ChildConditionNodes.Count());

            foreach (var child in composedConditionNode.ChildConditionNodes)
            {
                conditionNodeDataModels.Add(child.ToExportConditionNode());
            }

            return new ExportComposedConditionNode
            {
                ChildConditionNodes = conditionNodeDataModels,
                LogicalOperator = composedConditionNode.LogicalOperator.ToString(),
            };
        }

        private static ConditionNodeViewModel ToViewModel(this IConditionNode rootCondition)
        {
            if (rootCondition.LogicalOperator == LogicalOperators.Eval ||
                rootCondition.LogicalOperator == LogicalOperators.Unknown)
            {
                var condition = rootCondition as ValueConditionNode;

                return new ValueConditionNodeViewModel
                {
                    Condition = condition.Condition,
                    DataType = condition.RightOperand.DataType.ToString(),
                    LogicalOperator = condition.LogicalOperator.ToString(),
                    RightOperand = condition.RightOperand.Value,
                    Operator = condition.Operator.ToString(),
                };
            }

            var composedConditionNode = rootCondition as ComposedConditionNode;

            var conditionNodeDataModels = new List<ConditionNodeViewModel>(composedConditionNode.ChildConditionNodes.Count());

            foreach (var child in composedConditionNode.ChildConditionNodes)
            {
                conditionNodeDataModels.Add(child.ToViewModel());
            }

            return new ComposedConditionNodeViewModel
            {
                ChildConditionNodes = conditionNodeDataModels,
                LogicalOperator = composedConditionNode.LogicalOperator.ToString(),
            };
        }
    }
}