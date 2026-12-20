namespace Regulae.Evaluation.Compiled
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using Regulae;
    using Regulae.ConditionNodes;

    /// <summary>
    /// Compares condition trees by content: logical operators, conditions, operators, operands and
    /// child nodes (in order). Node <see cref="IConditionNode.Properties"/> are ignored, as they do
    /// not take part in evaluation.
    /// </summary>
    internal sealed class ConditionNodeStructuralComparer : IEqualityComparer<IConditionNode>
    {
        public static readonly ConditionNodeStructuralComparer Instance = new();

        private ConditionNodeStructuralComparer()
        {
        }

        public bool Equals(IConditionNode? x, IConditionNode? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            if (x is null || y is null || x.LogicalOperator != y.LogicalOperator)
            {
                return false;
            }

            return (x, y) switch
            {
                (ValueConditionNode vx, ValueConditionNode vy) =>
                    string.Equals(vx.Condition, vy.Condition, StringComparison.Ordinal)
                    && vx.Operator == vy.Operator
                    && OperandEquals(vx.RightOperand, vy.RightOperand),
                (ComposedConditionNode cx, ComposedConditionNode cy) => ChildrenEquals(cx.ChildConditionNodes, cy.ChildConditionNodes),
                _ => false,
            };
        }

        public int GetHashCode(IConditionNode obj)
        {
            ArgumentNullException.ThrowIfNull(obj);

            var hashCode = new HashCode();
            hashCode.Add(obj.LogicalOperator);

            switch (obj)
            {
                case ValueConditionNode valueConditionNode:
                    hashCode.Add(valueConditionNode.Condition, StringComparer.Ordinal);
                    hashCode.Add(valueConditionNode.Operator);
                    AddOperand(ref hashCode, valueConditionNode.RightOperand);
                    break;

                case ComposedConditionNode composedConditionNode:
                    foreach (var child in composedConditionNode.ChildConditionNodes)
                    {
                        hashCode.Add(this.GetHashCode(child));
                    }

                    break;
            }

            return hashCode.ToHashCode();
        }

        private static void AddOperand(ref HashCode hashCode, Operand? operand)
        {
            if (operand is null)
            {
                return;
            }

            hashCode.Add(operand.DataType);
            hashCode.Add(operand.Cardinality);

            if (operand.Value is IEnumerable enumerable && operand.Value is not string)
            {
                foreach (var item in enumerable)
                {
                    hashCode.Add(item);
                }
            }
            else
            {
                hashCode.Add(operand.Value);
            }
        }

        private static bool OperandEquals(Operand? x, Operand? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            if (x is null || y is null || x.DataType != y.DataType || x.Cardinality != y.Cardinality)
            {
                return false;
            }

            if (x.Value is IEnumerable xEnumerable && x.Value is not string)
            {
                return y.Value is IEnumerable yEnumerable && y.Value is not string
                    && xEnumerable.Cast<object?>().SequenceEqual(yEnumerable.Cast<object?>());
            }

            return Equals(x.Value, y.Value);
        }

        private bool ChildrenEquals(IEnumerable<IConditionNode> x, IEnumerable<IConditionNode> y)
        {
            using var xEnumerator = x.GetEnumerator();
            using var yEnumerator = y.GetEnumerator();

            while (true)
            {
                var xHasNext = xEnumerator.MoveNext();
                var yHasNext = yEnumerator.MoveNext();

                if (xHasNext != yHasNext)
                {
                    return false;
                }

                if (!xHasNext)
                {
                    return true;
                }

                if (!this.Equals(xEnumerator.Current, yEnumerator.Current))
                {
                    return false;
                }
            }
        }
    }
}
