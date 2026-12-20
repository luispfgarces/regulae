namespace Regulae.Tests.Evaluation.Compiled
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Threading;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Moq;
    using Regulae;
    using Regulae.ConditionNodes;
    using Regulae.Evaluation;
    using Regulae.Evaluation.Compiled;
    using Xunit;

    public class CompiledConditionsCacheTests
    {
        private readonly IRuleConditionsExpressionBuilder ruleConditionsExpressionBuilder;

        public CompiledConditionsCacheTests()
        {
            Expression<Func<IDictionary<string, Operand>, bool>> expression = (_) => true;
            this.ruleConditionsExpressionBuilder = Mock.Of<IRuleConditionsExpressionBuilder>();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()))
                .Returns(expression);
        }

        [Theory]
        [InlineData(0L, 1_000)]
        [InlineData(512L * 1024 * 1024, 1_048)]
        [InlineData(4L * 1024 * 1024 * 1024, 8_388)]
        [InlineData(32L * 1024 * 1024 * 1024, 67_108)]
        [InlineData(1024L * 1024 * 1024 * 1024, 100_000)]
        public void ComputeMaxEntries_GivenAvailableMemory_UsesTwoPercentWithinBounds(long availableMemoryBytes, int expected)
        {
            // Act
            var actual = CompiledConditionsCache.ComputeMaxEntries(availableMemoryBytes);

            // Assert
            actual.Should().Be(expected);
        }

        [Fact]
        public void Constructor_GivenMaxEntriesOption_UsesIt()
        {
            // Act
            var sut = new CompiledConditionsCache(this.ruleConditionsExpressionBuilder, new CompiledConditionsCacheOptions { MaxEntries = 42 });

            // Assert
            sut.MaxEntries.Should().Be(42);
        }

        [Fact]
        public void GetOrCompile_GivenDifferentInstancesWithSameContent_CompilesOnce()
        {
            // Arrange
            var sut = new CompiledConditionsCache(this.ruleConditionsExpressionBuilder, new CompiledConditionsCacheOptions());

            // Act
            var first = sut.GetOrCompile(CreateNode("PT"));
            var second = sut.GetOrCompile(CreateNode("PT"));

            // Assert
            second.Should().BeSameAs(first);
            this.VerifyCompilations(1);
        }

        [Fact]
        public void GetOrCompile_GivenDifferentContent_CompilesEach()
        {
            // Arrange
            var sut = new CompiledConditionsCache(this.ruleConditionsExpressionBuilder, new CompiledConditionsCacheOptions());

            // Act
            var first = sut.GetOrCompile(CreateNode("PT"));
            var second = sut.GetOrCompile(CreateNode("ES"));

            // Assert
            second.Should().NotBeSameAs(first);
            this.VerifyCompilations(2);
        }

        [Fact]
        public void GetOrCompile_GivenContentTierIsFull_ClearsItAndKeepsWorking()
        {
            // Arrange
            var sut = new CompiledConditionsCache(this.ruleConditionsExpressionBuilder, new CompiledConditionsCacheOptions { MaxEntries = 2 });
            var keptNode = CreateNode("A");
            sut.GetOrCompile(keptNode);
            sut.GetOrCompile(CreateNode("B"));

            // Act
            sut.GetOrCompile(CreateNode("C"));
            var keptAgain = sut.GetOrCompile(keptNode);

            // Assert
            sut.ContentEntriesCount.Should().BeLessThanOrEqualTo(2);
            keptAgain.Should().NotBeNull();
            this.VerifyCompilations(3, "the instance tier still holds the first node after the content tier is cleared");
        }

        [Fact]
        public async Task GetOrCompile_GivenConcurrentCallsForSameContent_CompilesOnce()
        {
            // Arrange
            var compilations = 0;
            var expressionBuilder = Mock.Of<IRuleConditionsExpressionBuilder>();
            Mock.Get(expressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Exact))
                .Returns(() =>
                {
                    Interlocked.Increment(ref compilations);
                    Thread.Sleep(20);
                    Expression<Func<IDictionary<string, Operand>, bool>> expression = (_) => true;
                    return expression;
                });
            Mock.Get(expressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Search))
                .Returns((Expression<Func<IDictionary<string, Operand>, bool>>)((_) => true));
            var sut = new CompiledConditionsCache(expressionBuilder, new CompiledConditionsCacheOptions());

            // Act
            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => sut.GetOrCompile(CreateNode("PT")))));

            // Assert
            compilations.Should().Be(1);
            results.Distinct().Should().HaveCount(1);
        }

        [Fact]
        public void GetOrCompile_GivenCompilationFails_ThrowsAndRetriesOnNextCall()
        {
            // Arrange
            var calls = 0;
            var expressionBuilder = Mock.Of<IRuleConditionsExpressionBuilder>();
            Mock.Get(expressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()))
                .Returns(() =>
                {
                    if (calls++ == 0)
                    {
                        throw new InvalidOperationException("First attempt fails.");
                    }

                    Expression<Func<IDictionary<string, Operand>, bool>> expression = (_) => true;
                    return expression;
                });
            var sut = new CompiledConditionsCache(expressionBuilder, new CompiledConditionsCacheOptions());
            var node = CreateNode("PT");

            // Act
            var firstAttempt = () => sut.GetOrCompile(node);

            // Assert
            firstAttempt.Should().Throw<InvalidOperationException>();
            sut.GetOrCompile(node).Should().NotBeNull();
        }

        private static IConditionNode CreateNode(string value)
            => new ComposedConditionNode(
                LogicalOperators.And,
                new IConditionNode[]
                {
                    new ValueConditionNode("Country", Operators.Equal, new Operand(value)),
                    new ValueConditionNode("Currency", Operators.In, new Operand(new[] { "EUR", "USD" })),
                });

        private void VerifyCompilations(int count, string because = "")
        {
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Exact), Times.Exactly(count), because);
        }
    }
}
