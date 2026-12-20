namespace Regulae.Tests.Evaluation.Compiled
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using FluentAssertions;
    using Moq;
    using Regulae;
    using Regulae.Builder.Generic;
    using Regulae.Evaluation;
    using Regulae.Evaluation.Compiled;
    using Regulae.Tests.TestStubs;
    using Xunit;

    public class CompiledConditionsEvalEngineTests
    {
        private readonly CompiledConditionsCache compiledConditionsCache;
        private readonly IRuleConditionsExpressionBuilder ruleConditionsExpressionBuilder;

        public CompiledConditionsEvalEngineTests()
        {
            Expression<Func<IDictionary<string, Operand>, bool>> matchExpression = (_) => true;
            Expression<Func<IDictionary<string, Operand>, bool>> searchExpression = (_) => false;
            this.ruleConditionsExpressionBuilder = Mock.Of<IRuleConditionsExpressionBuilder>();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Exact))
                .Returns(matchExpression);
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Search))
                .Returns(searchExpression);
            this.compiledConditionsCache = new CompiledConditionsCache(this.ruleConditionsExpressionBuilder, new CompiledConditionsCacheOptions());
        }

        [Fact]
        public void Eval_GivenExcludeRulesWithoutSearchConditionsAndMissingSearchConditions_ReturnsFalseWithoutCompiling()
        {
            // Arrange
            var rule = (Rule)CreateTestRule().Rule;
            var evaluationOptions = new EvaluationOptions
            {
                ExcludeRulesWithoutSearchConditions = true,
                MatchMode = MatchModes.Search,
            };

            var conditionsTreeAnalyzer = Mock.Of<IConditionsTreeAnalyzer>();
            Mock.Get(conditionsTreeAnalyzer)
                .Setup(x => x.AreAllSearchConditionsPresent(It.IsAny<IConditionNode>(), It.IsAny<IDictionary<string, Operand>>()))
                .Returns(false);

            var sut = new CompiledConditionsEvalEngine(conditionsTreeAnalyzer, this.compiledConditionsCache);

            // Act
            var result = sut.Eval(rule.RootCondition!, new Dictionary<string, Operand>(), evaluationOptions);

            // Assert
            result.Should().BeFalse();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()), Times.Never());
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void Eval_GivenMatchMode_EvaluatesTheDelegateForThatMode(bool searchMode, bool expected)
        {
            // Arrange
            var rule = (Rule)CreateTestRule().Rule;
            var evaluationOptions = new EvaluationOptions
            {
                ExcludeRulesWithoutSearchConditions = false,
                MatchMode = searchMode ? MatchModes.Search : MatchModes.Exact,
            };

            var sut = new CompiledConditionsEvalEngine(Mock.Of<IConditionsTreeAnalyzer>(), this.compiledConditionsCache);

            // Act
            var result = sut.Eval(rule.RootCondition!, new Dictionary<string, Operand>(), evaluationOptions);

            // Assert
            result.Should().Be(expected);
        }

        [Fact]
        public void Eval_GivenSameConditionNodeEvaluatedTwice_CompilesOnceAndDoesNotChangeTheNode()
        {
            // Arrange
            var rule = (Rule)CreateTestRule().Rule;
            var evaluationOptions = new EvaluationOptions
            {
                ExcludeRulesWithoutSearchConditions = false,
                MatchMode = MatchModes.Exact,
            };

            var sut = new CompiledConditionsEvalEngine(Mock.Of<IConditionsTreeAnalyzer>(), this.compiledConditionsCache);

            // Act
            sut.Eval(rule.RootCondition!, new Dictionary<string, Operand>(), evaluationOptions);
            sut.Eval(rule.RootCondition!, new Dictionary<string, Operand>(), evaluationOptions);

            // Assert
            rule.RootCondition!.Properties.Should().BeEmpty();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Exact), Times.Once());
        }

        private static RuleBuilderResult<RulesetNames, ConditionNames> CreateTestRule() => Rule.Create<RulesetNames, ConditionNames>("Test rule")
            .InRuleset(RulesetNames.Type1)
            .SetContent("Test content")
            .Since(DateTime.UtcNow)
            .ApplyWhen(ConditionNames.IsoCurrency, Operators.Equal, "EUR")
            .Build();
    }
}
