namespace Regulae.IntegrationTests.Common.Features.RulesEngine
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Extensions;
    using Regulae.Generic;
    using Regulae.IntegrationTests.Common.Features.Stubs;
    using Xunit;

    public abstract class RulesEngineTestsBase : IAsyncLifetime
    {
        private readonly RulesetNames testRuleset;

        protected RulesEngineTestsBase(RulesetNames testRuleset)
        {
            this.testRuleset = testRuleset;
        }

        protected IRulesEngine<RulesetNames, ConditionNames> CompiledRulesEngine { get; private set; } = default!;

        protected IRulesEngine<RulesetNames, ConditionNames> InterpretedRulesEngine { get; private set; } = default!;

        public Task DisposeAsync() => Task.CompletedTask;

        public async Task InitializeAsync()
        {
            this.CompiledRulesEngine = await this.CreateRulesEngineAsync(EvaluationStrategies.Compiled);
            this.InterpretedRulesEngine = await this.CreateRulesEngineAsync(EvaluationStrategies.Interpreted);

            foreach (var ruleSpecification in this.CreateTestRules())
            {
                await this.CompiledRulesEngine.AddRuleAsync(ruleSpecification.Rule, ruleSpecification.RuleAddPriorityOption);
                await this.InterpretedRulesEngine.AddRuleAsync(ruleSpecification.Rule, ruleSpecification.RuleAddPriorityOption);
            }
        }

        protected static DateTime UtcDate(string date)
            => DateTime.Parse(date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

        protected async Task<OperationResult> ActivateRuleAsync(Rule<RulesetNames, ConditionNames> rule, bool compiled)
        {
            if (compiled)
            {
                return await CompiledRulesEngine.ActivateRuleAsync(rule);
            }
            else
            {
                return await InterpretedRulesEngine.ActivateRuleAsync(rule);
            }
        }

        protected abstract Task<IRulesDataSource> CreateDataSourceAsync();

        protected abstract IEnumerable<RuleSpecification> CreateTestRules();

        protected async Task<OperationResult> DeactivateRuleAsync(Rule<RulesetNames, ConditionNames> rule, bool compiled)
        {
            if (compiled)
            {
                return await CompiledRulesEngine.DeactivateRuleAsync(rule);
            }
            else
            {
                return await InterpretedRulesEngine.DeactivateRuleAsync(rule);
            }
        }

        protected async Task<Rule<RulesetNames, ConditionNames>> MatchOneAsync(
            DateTime matchDate,
            IDictionary<ConditionNames, object> conditions,
            bool compiled)
        {
            if (compiled)
            {
                return await CompiledRulesEngine.MatchOneAsync(this.testRuleset, matchDate, conditions);
            }
            else
            {
                return await InterpretedRulesEngine.MatchOneAsync(this.testRuleset, matchDate, conditions);
            }
        }

        protected async Task<OperationResult> UpdateRuleAsync(Rule<RulesetNames, ConditionNames> rule, bool compiled)
        {
            if (compiled)
            {
                return await CompiledRulesEngine.UpdateRuleAsync(rule);
            }
            else
            {
                return await InterpretedRulesEngine.UpdateRuleAsync(rule);
            }
        }

        private async Task<IRulesEngine<RulesetNames, ConditionNames>> CreateRulesEngineAsync(EvaluationStrategies evaluationStrategy)
        {
            var rulesEngine = RulesEngineBuilder
                .CreateRulesEngine()
                .SetDataSource(await this.CreateDataSourceAsync())
                .Configure(c => c.UseEvaluationStrategy(evaluationStrategy)
                    .UseSmallestNumberPriorityCriteria())
                .Build();
            var genericRulesEngine = rulesEngine.MakeGeneric<RulesetNames, ConditionNames>(opt =>
            {
                opt.AutoCreateConditions = true;
            });
            await genericRulesEngine.CreateRulesetAsync(this.testRuleset);

            return genericRulesEngine;
        }
    }
}
