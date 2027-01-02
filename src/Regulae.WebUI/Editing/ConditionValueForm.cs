namespace Regulae.WebUI.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Regulae.ConditionNodes;

    /// <summary>
    /// A row of the conditions editor.
    /// </summary>
    public sealed class ConditionValueForm : ConditionNodeForm
    {
        private static readonly Operators[] booleanOperators = [Operators.Equal, Operators.NotEqual];

        private static readonly Operators[] numberOperators =
        [
            Operators.Equal,
            Operators.NotEqual,
            Operators.GreaterThan,
            Operators.GreaterThanOrEqual,
            Operators.LesserThan,
            Operators.LesserThanOrEqual,
            Operators.In,
            Operators.NotIn,
        ];

        private static readonly Operators[] stringOperators =
        [
            Operators.Equal,
            Operators.NotEqual,
            Operators.In,
            Operators.NotIn,
            Operators.Contains,
            Operators.NotContains,
            Operators.StartsWith,
            Operators.NotStartsWith,
            Operators.EndsWith,
            Operators.NotEndsWith,
            Operators.CaseInsensitiveStartsWith,
            Operators.CaseInsensitiveEndsWith,
        ];

        /// <summary>
        /// Gets the operators that fit the data type of the condition.
        /// </summary>
        public IReadOnlyList<Operators> AllowedOperators => this.Condition?.DataType switch
        {
            DataTypes.Boolean => booleanOperators,
            DataTypes.Integer or DataTypes.Decimal => numberOperators,
            DataTypes.String => stringOperators,
            _ => [],
        };

        /// <summary>
        /// Gets the chosen condition, or <c>null</c> when none is chosen yet.
        /// </summary>
        public ConditionOption Condition { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the operator takes a list, which is entered with one value per line.
        /// </summary>
        public bool IsList => this.Operator is Operators.In or Operators.NotIn;

        /// <summary>
        /// Gets or sets the operator.
        /// </summary>
        public Operators Operator { get; set; } = Operators.Equal;

        /// <summary>
        /// Gets or sets the text of the value.
        /// </summary>
        public string Value { get; set; }

        /// <summary>
        /// Chooses the condition. The operator and the value are kept when the data type stays the same.
        /// </summary>
        public void SelectCondition(ConditionOption condition)
        {
            if (this.Condition?.DataType != condition.DataType)
            {
                this.Operator = Operators.Equal;
                this.Value = condition.DataType == DataTypes.Boolean ? "true" : null;
            }

            this.Condition = condition;
        }

        /// <inheritdoc/>
        public override IConditionNode ToConditionNode(ICollection<string> errors)
        {
            if (this.Condition is null)
            {
                errors.Add("Choose a condition on every row, or remove the row.");
                return null;
            }

            var value = this.Condition.DataType switch
            {
                DataTypes.Boolean => this.ReadValue<bool>(bool.TryParse, "is not true or false.", errors),
                DataTypes.Decimal => this.ReadValue<decimal>(ValueParser.TryParseDecimal, ValueParser.NotDecimalMessage, errors),
                DataTypes.Integer => this.ReadValue<int>(ValueParser.TryParseInteger, ValueParser.NotIntegerMessage, errors),
                DataTypes.String => this.ReadValue<string>(TryGetString, string.Empty, errors),
                _ => throw new NotSupportedException($"Data type is not supported: '{this.Condition.DataType}'."),
            };
            return value is null ? null : new ValueConditionNode(this.Condition.Name, this.Operator, new Operand(value));
        }

        private static bool TryGetString(string text, out string value)
        {
            value = text;
            return true;
        }

        private object ReadValue<T>(TryParseValue<T> tryParse, string invalidMessage, ICollection<string> errors)
        {
            var texts = this.IsList
                ? (this.Value ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : new[] { this.Value }.Where(v => !string.IsNullOrEmpty(v)).ToArray();
            if (texts.Length == 0)
            {
                errors.Add($"Condition '{this.Condition.Name}': enter a value.");
                return null;
            }

            var values = new List<T>(texts.Length);
            foreach (var text in texts)
            {
                if (tryParse(text, out var value))
                {
                    values.Add(value);
                }
                else
                {
                    errors.Add($"Condition '{this.Condition.Name}': '{text}' {invalidMessage}");
                }
            }

            if (values.Count < texts.Length)
            {
                return null;
            }

            return this.IsList ? values.ToArray() : values[0];
        }

        private delegate bool TryParseValue<T>(string text, out T value);
    }
}
