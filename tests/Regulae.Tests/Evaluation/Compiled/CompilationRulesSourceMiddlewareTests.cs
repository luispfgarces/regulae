namespace Regulae.Tests.Evaluation.Compiled
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Moq;
    using Regulae;
    using Regulae.Builder.Generic;
    using Regulae.Evaluation;
    using Regulae.Evaluation.Compiled;
    using Regulae.Source;
    using Regulae.Tests.TestStubs;
    using Xunit;

    public class CompilationRulesSourceMiddlewareTests
    {
        private readonly CompiledConditionsCache compiledConditionsCache;
        private readonly IRuleConditionsExpressionBuilder ruleConditionsExpressionBuilder;

        public CompilationRulesSourceMiddlewareTests()
        {
            Expression<Func<IDictionary<string, Operand>, bool>> expression = (_) => true;
            this.ruleConditionsExpressionBuilder = Mock.Of<IRuleConditionsExpressionBuilder>();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()))
                .Returns(expression);
            this.compiledConditionsCache = new CompiledConditionsCache(this.ruleConditionsExpressionBuilder, new CompiledConditionsCacheOptions());
        }

        [Fact]
        public async Task HandleSaveRulesAsync_GivenAddedRuleWithCondition_CompilesIntoCacheWithoutChangingRuleAndProceeds()
        {
            // Arrange
            var rule = (Rule)CreateTestRule(withCondition: true).Rule;
            var args = CreateSaveRulesArgs(rulesToAdd: [rule]);
            var nextDelegateWasInvoked = false;
            var middleware = new CompilationRulesSourceMiddleware(this.compiledConditionsCache);

            // Act
            await middleware.HandleSaveRulesAsync(args, _ =>
            {
                nextDelegateWasInvoked = true;
                return new ValueTask();
            });

            // Assert
            nextDelegateWasInvoked.Should().BeTrue();
            rule.RootCondition!.Properties.Should().BeEmpty();
            this.VerifyCompiledOnce();
        }

        [Fact]
        public async Task HandleSaveRulesAsync_GivenAddedRuleWithoutConditions_ProceedsWithoutCompiling()
        {
            // Arrange
            var rule = (Rule)CreateTestRule(withCondition: false).Rule;
            var args = CreateSaveRulesArgs(rulesToAdd: [rule]);
            var nextDelegateWasInvoked = false;
            var middleware = new CompilationRulesSourceMiddleware(this.compiledConditionsCache);

            // Act
            await middleware.HandleSaveRulesAsync(args, _ =>
            {
                nextDelegateWasInvoked = true;
                return new ValueTask();
            });

            // Assert
            nextDelegateWasInvoked.Should().BeTrue();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()), Times.Never());
        }

        [Fact]
        public async Task HandleSaveRulesAsync_GivenAddedRuleWhoseConditionsFailToCompile_ThrowsAndDoesNotProceed()
        {
            // Arrange
            var failingExpressionBuilder = Mock.Of<IRuleConditionsExpressionBuilder>();
            Mock.Get(failingExpressionBuilder)
                .Setup(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()))
                .Throws(new NotSupportedException("Unsupported condition."));
            var cache = new CompiledConditionsCache(failingExpressionBuilder, new CompiledConditionsCacheOptions());
            var rule = (Rule)CreateTestRule(withCondition: true).Rule;
            var nextDelegateWasInvoked = false;
            var middleware = new CompilationRulesSourceMiddleware(cache);

            // Act
            var act = async () => await middleware.HandleSaveRulesAsync(CreateSaveRulesArgs(rulesToAdd: [rule]), _ =>
            {
                nextDelegateWasInvoked = true;
                return new ValueTask();
            });

            // Assert
            await act.Should().ThrowAsync<NotSupportedException>();
            nextDelegateWasInvoked.Should().BeFalse();
        }

        [Fact]
        public async Task HandleGetRulesAsync_GivenArgsAndNextDelegate_ReturnsNextDelegateRulesUnchangedWithoutCompiling()
        {
            // Arrange
            var rule = (Rule)CreateTestRule(withCondition: true).Rule;
            IReadOnlyCollection<Rule> expectedRules = new[] { rule };
            var args = new GetRulesArgs
            {
                Ruleset = RulesetNames.Type1.ToString(),
                DateBegin = DateTime.UtcNow.AddDays(-1),
                DateEnd = DateTime.UtcNow.AddDays(1),
            };
            var middleware = new CompilationRulesSourceMiddleware(this.compiledConditionsCache);

            // Act
            var actualRules = await middleware.HandleGetRulesAsync(args, _ => new ValueTask<IReadOnlyCollection<Rule>>(expectedRules));

            // Assert
            actualRules.Should().BeSameAs(expectedRules);
            rule.RootCondition!.Properties.Should().BeEmpty();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()), Times.Never());
        }

        [Fact]
        public async Task HandleGetRulesFilteredAsync_GivenArgsAndNextDelegate_ReturnsNextDelegateRulesUnchangedWithoutCompiling()
        {
            // Arrange
            var rule = (Rule)CreateTestRule(withCondition: true).Rule;
            IReadOnlyCollection<Rule> expectedRules = new[] { rule };
            var args = new GetRulesFilteredArgs { Ruleset = RulesetNames.Type1.ToString() };
            var middleware = new CompilationRulesSourceMiddleware(this.compiledConditionsCache);

            // Act
            var actualRules = await middleware.HandleGetRulesFilteredAsync(args, _ => new ValueTask<IReadOnlyCollection<Rule>>(expectedRules));

            // Assert
            actualRules.Should().BeSameAs(expectedRules);
            rule.RootCondition!.Properties.Should().BeEmpty();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()), Times.Never());
        }

        [Fact]
        public async Task HandleSaveRulesAsync_GivenUpdatedRuleWithCondition_ProceedsWithoutCompiling()
        {
            // Arrange
            var rule = (Rule)CreateTestRule(withCondition: true).Rule;
            var args = CreateSaveRulesArgs(rulesToUpdate: [rule]);
            var nextDelegateWasInvoked = false;
            var middleware = new CompilationRulesSourceMiddleware(this.compiledConditionsCache);

            // Act
            await middleware.HandleSaveRulesAsync(args, _ =>
            {
                nextDelegateWasInvoked = true;
                return new ValueTask();
            });

            // Assert
            nextDelegateWasInvoked.Should().BeTrue();
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), It.IsAny<MatchModes>()), Times.Never());
        }

        private static SaveRulesArgs CreateSaveRulesArgs(Rule[] rulesToAdd = null, Rule[] rulesToUpdate = null)
            => new() { Batch = new RulesBatch(RulesetNames.Type1.ToString(), rulesToAdd ?? [], rulesToUpdate ?? [], new Dictionary<string, int>()) };

        private static RuleBuilderResult<RulesetNames, ConditionNames> CreateTestRule(bool withCondition)
        {
            var ruleBuilder = Rule.Create<RulesetNames, ConditionNames>("Test rule")
                .InRuleset(RulesetNames.Type1)
                .SetContent("Test content")
                .Since(DateTime.UtcNow);

            if (withCondition)
            {
                ruleBuilder.ApplyWhen(ConditionNames.IsoCountryCode, Operators.Equal, "PT");
            }

            return ruleBuilder.Build();
        }

        private void VerifyCompiledOnce()
        {
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Exact), Times.Once());
            Mock.Get(this.ruleConditionsExpressionBuilder)
                .Verify(x => x.BuildExpression(It.IsAny<IConditionNode>(), MatchModes.Search), Times.Once());
        }
    }
}
