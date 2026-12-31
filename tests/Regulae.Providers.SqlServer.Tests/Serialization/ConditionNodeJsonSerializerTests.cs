namespace Regulae.Providers.SqlServer.Tests.Serialization
{
    using System;
    using System.Collections.Generic;
    using FluentAssertions;
    using Regulae;
    using Regulae.ConditionNodes;
    using Regulae.Providers.SqlServer.Serialization;
    using Xunit;

    public class ConditionNodeJsonSerializerTests
    {
        // Stored rules depend on this format, so it can't change without upgrading them.
        private const string Json =
            "{\"op\":\"And\",\"children\":["
            + "{\"op\":\"Eval\",\"condition\":\"Country\",\"operator\":\"In\",\"dataType\":\"String\",\"cardinality\":\"Many\",\"value\":[\"PT\",\"São Tomé\"]},"
            + "{\"op\":\"Eval\",\"condition\":\"Amount\",\"operator\":\"GreaterThan\",\"dataType\":\"Decimal\",\"cardinality\":\"One\",\"value\":\"99.90\",\"properties\":{\"Order\":5}}"
            + "]}";

        [Fact]
        public void Serialize_GivenTree_WritesJson()
        {
            // Arrange
            var amount = new ValueConditionNode("Amount", Operators.GreaterThan, new Operand(99.90m));
            amount.Properties["Order"] = 5;
            var tree = new ComposedConditionNode(
                LogicalOperators.And,
                [new ValueConditionNode("Country", Operators.In, new Operand(new[] { "PT", "São Tomé" })), amount]);

            // Act
            var json = ConditionNodeJsonSerializer.Serialize(tree);

            // Assert
            json.Should().Be(Json);
        }

        [Fact]
        public void Deserialize_GivenJson_CreatesTree()
        {
            // Act
            var tree = ConditionNodeJsonSerializer.Deserialize(Json);

            // Assert
            var children = tree.Should().BeOfType<ComposedConditionNode>().Subject.ChildConditionNodes;
            children.Should().SatisfyRespectively(
                country => country.Should().BeOfType<ValueConditionNode>().Which.RightOperand.Value.Should().BeEquivalentTo(new[] { "PT", "São Tomé" }),
                amount =>
                {
                    amount.Should().BeOfType<ValueConditionNode>().Which.RightOperand.Value.Should().Be(99.90m);
                    amount.Properties.Should().Equal(new Dictionary<string, object> { ["Order"] = 5 });
                });
        }

        [Fact]
        public void Serialize_Given63NestedGroups_CanBeDeserialized()
        {
            // Act
            var tree = ConditionNodeJsonSerializer.Deserialize(ConditionNodeJsonSerializer.Serialize(Nest(63)));

            // Assert
            var depth = 0;
            while (tree is ComposedConditionNode composedConditionNode)
            {
                depth++;
                tree = System.Linq.Enumerable.First(composedConditionNode.ChildConditionNodes);
            }

            depth.Should().Be(63);
        }

        [Fact]
        public void Serialize_Given64NestedGroups_ThrowsInvalidOperationException()
        {
            // Act
            var act = () => ConditionNodeJsonSerializer.Serialize(Nest(64));

            // Assert
            act.Should().Throw<InvalidOperationException>().WithMessage("*nested more than 63 levels*");
        }

        private static IConditionNode Nest(int groups)
        {
            IConditionNode node = new ValueConditionNode("A", Operators.In, new Operand(new[] { 1, 2 }));
            for (var i = 0; i < groups; i++)
            {
                node = new ComposedConditionNode(LogicalOperators.And, [node]);
            }

            return node;
        }
    }
}
