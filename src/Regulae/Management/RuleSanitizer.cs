namespace Regulae.Management
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae.ConditionNodes;
    using Regulae.Evaluation;
    using Regulae.Source;

    internal sealed class RuleSanitizer : IRuleSanitizer
    {
        private readonly IDataTypesConfigurationProvider dataTypesConfigurationProvider;
        private readonly IRulesSource rulesSource;

        public RuleSanitizer(
            IRulesSource rulesSource,
            IDataTypesConfigurationProvider dataTypesConfigurationProvider)
        {
            this.rulesSource = rulesSource;
            this.dataTypesConfigurationProvider = dataTypesConfigurationProvider;
        }

        public async ValueTask<OperationResult> SanitizeAsync(Rule rule)
        {
            if (rule.RootCondition is not null)
            {
                var errors = new List<OperationError>();
                var conditions = await this.rulesSource.GetConditionsAsync(new GetConditionsArgs()).ConfigureAwait(false);
                this.SanitizeCondition(rule.RootCondition, conditions, errors);

                if (errors.Count > 0)
                {
                    return Operation.Failure(errors);
                }
            }

            return Operation.Success();
        }

        private void SanitizeCondition(IConditionNode conditionNode, IReadOnlyDictionary<string, Condition> conditions, List<OperationError> errors)
        {
            if (conditionNode is ComposedConditionNode composedCondition)
            {
                foreach (var childCondition in composedCondition.ChildConditionNodes)
                {
                    this.SanitizeCondition(childCondition, conditions, errors);
                }
            }
            else
            {
                var valueCondition = (ValueConditionNode)conditionNode;
                if (!conditions.TryGetValue(valueCondition.Condition, out var condition))
                {
                    errors.Add(OperationError.Create(
                        Constants.ErrorCodes.R0030,
                        $"The condition '{valueCondition.Condition}' does not exist. Please create the condition before using it on rules."));
                    return;
                }

                if (valueCondition.RightOperand.DataType != condition.DataType)
                {
                    object converted;
                    if (valueCondition.RightOperand.Cardinality == Cardinalities.One)
                    {
                        var dataTypeConfiguration = this.dataTypesConfigurationProvider.GetDataTypeConfiguration(condition.DataType);

                        if (valueCondition.RightOperand.DataType == DataTypes.String && !dataTypeConfiguration.ValuePattern.IsMatch((string)valueCondition.RightOperand.Value!))
                        {
                            errors.Add(OperationError.Create(Constants.ErrorCodes.R0026, $"Condition '{condition.Name}' value '{valueCondition.RightOperand.Value!}' is not a valid value for {condition.DataType}."));
                            return;
                        }

                        try
                        {
                            converted = Convert.ChangeType(valueCondition.RightOperand.Value!
                                ?? dataTypeConfiguration.OneCardinality.Default, dataTypeConfiguration.OneCardinality.Type, CultureInfo.InvariantCulture);

                            valueCondition.RightOperand = new Operand(converted, condition.DataType, Cardinalities.One);
                        }
                        catch (InvalidCastException)
                        {
                            errors.Add(OperationError.Create(Constants.ErrorCodes.R0027, $"Condition '{condition.Name}' value '{valueCondition.RightOperand.Value!}' is not convertible to {dataTypeConfiguration.OneCardinality.Type.Name}."));
                        }
                    }
                    else
                    {
                        if (valueCondition.RightOperand.Value is IEnumerable enumerable)
                        {
                            converted = enumerable.Cast<object>();
                            valueCondition.RightOperand = new Operand(converted, condition.DataType, Cardinalities.One);
                        }

                        errors.Add(OperationError.Create(Constants.ErrorCodes.R0028, $"Condition '{condition.Name}' value must be of type {nameof(IEnumerable)}."));
                    }
                }
            }
        }
    }
}