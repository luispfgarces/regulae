namespace Regulae.Tests.Evaluation.Compiled
{
    using System.Collections.Generic;
    using FluentAssertions;
    using Regulae;
    using Regulae.ConditionNodes;
    using Regulae.Evaluation.Compiled;
    using Xunit;

    public class ConditionNodeStructuralComparerTests
    {
        private readonly ConditionNodeStructuralComparer sut = ConditionNodeStructuralComparer.Instance;

        public static IEnumerable<object[]> DifferentTrees => new[]
        {
            new object[] { Tree(country: "ES") },
            new object[] { Tree(currencies: new[] { "EUR", "GBP" }) },
            new object[] { Tree(currencies: new[] { "USD", "EUR" }) },
            new object[] { Tree(logicalOperator: LogicalOperators.Or) },
            new object[] { Tree(countryOperator: Operators.NotEqual) },
            new object[] { Tree(countryCondition: "Region") },
            new object[] { new ComposedConditionNode(LogicalOperators.And, new IConditionNode[] { new ValueConditionNode("Country", Operators.Equal, new Operand("PT")) }) },
            new object[] { new ValueConditionNode("Country", Operators.Equal, new Operand("PT")) },
            new object[] { Tree(amount: 11) },
        };

        [Fact]
        public void Equals_GivenTreesWithSameContentAndDifferentProperties_AreEqualWithSameHashCode()
        {
            // Arrange
            var x = Tree();
            var y = Tree();
            y.Properties["some_property"] = "some value";

            // Act + Assert
            this.sut.Equals(x, y).Should().BeTrue();
            this.sut.GetHashCode(x).Should().Be(this.sut.GetHashCode(y));
        }

        [Theory]
        [MemberData(nameof(DifferentTrees))]
        public void Equals_GivenTreesWithDifferentContent_AreNotEqual(IConditionNode other)
        {
            // Act + Assert
            this.sut.Equals(Tree(), other).Should().BeFalse();
        }

        private static IConditionNode Tree(
            string country = "PT",
            string[]? currencies = null,
            LogicalOperators logicalOperator = LogicalOperators.And,
            Operators countryOperator = Operators.Equal,
            string countryCondition = "Country",
            int amount = 10)
            => new ComposedConditionNode(
                logicalOperator,
                new IConditionNode[]
                {
                    new ValueConditionNode(countryCondition, countryOperator, new Operand(country)),
                    new ValueConditionNode("Currency", Operators.In, new Operand(currencies ?? new[] { "EUR", "USD" })),
                    new ValueConditionNode("Amount", Operators.GreaterThan, new Operand(amount)),
                });
    }
}
