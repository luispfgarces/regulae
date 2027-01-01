#nullable disable
namespace Regulae.IntegrationTests.Common.Features.RulesEngine.RulesMatching
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Generic;
    using Regulae.IntegrationTests.Common.Features.Stubs;
    using Xunit;

    public abstract class RulesDeactivateAndActivateTestsBase : RulesEngineTestsBase
    {
        private static readonly string rule1Name = "DummyRule1";
        private static readonly string rule1Value = "DummyRule1 Value";
        private static readonly string rule2Name = "DummyRule2";
        private static readonly string rule2Value = "DummyRule2 Value";
        private static readonly DateTime ruleEndDate = new DateTime(2021, 02, 01);
        private static readonly DateTime ruleStartDate = new DateTime(2020, 01, 01);
        private static readonly RulesetNames testRuleset = RulesetNames.Sample1;
        private readonly Rule<RulesetNames, ConditionNames> rule1;
        private readonly Rule<RulesetNames, ConditionNames> rule2;

        protected RulesDeactivateAndActivateTestsBase()
            : base(testRuleset)
        {
            rule1 = Rule.Create<RulesetNames, ConditionNames>(rule1Name)
                .InRuleset(testRuleset)
                .SetContent(rule1Value)
                .Since(ruleStartDate)
                .Until(ruleEndDate)
                .Build().Rule;

            rule2 = Rule.Create<RulesetNames, ConditionNames>(rule2Name)
                .InRuleset(testRuleset)
                .SetContent(rule2Value)
                .Since(ruleStartDate).Until(ruleEndDate)
                .Build().Rule;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task RulesEngine_DeactivateThenActivateRule_Validations(bool compiled)
        {
            // Arrange
            var emptyConditions = new Dictionary<ConditionNames, object>();
            var matchDate = new DateTime(2020, 01, 02);

            // Act 1: Deactivate the rule
            var deactivateResult = await this.DeactivateRuleAsync(rule1, compiled);

            // Assert 1: Rule 2 must be found
            Assert.True(deactivateResult.IsSuccess);
            var actualMatch1 = await this.MatchOneAsync(matchDate, emptyConditions, compiled);
            Assert.NotNull(actualMatch1);
            Assert.Equal(rule2.Name, actualMatch1.Name);

            // Act 2: Activate the rule
            var activateResult = await this.ActivateRuleAsync(rule1, compiled);

            // Assert 2: Rule 1 must be found
            Assert.True(activateResult.IsSuccess);
            var actualMatch2 = await this.MatchOneAsync(matchDate, emptyConditions, compiled);
            Assert.NotNull(actualMatch2);
            Assert.Equal(rule1.Name, actualMatch2.Name);
        }

        protected override IEnumerable<RuleSpecification> CreateTestRules()
        {
            var ruleSpecs = new List<RuleSpecification>
            {
                new(rule1, RuleAddPriorityOption.AtNumber(1)),
                new(rule2, RuleAddPriorityOption.AtNumber(2))
            };

            return ruleSpecs;
        }
    }
}
