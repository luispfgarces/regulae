namespace Regulae.BenchmarkTests.Tests.Benchmark5
{
    using System.Threading.Tasks;
    using BenchmarkDotNet.Attributes;
    using Regulae;
    using Regulae.BenchmarkTests.Tests;
    using Regulae.Extensions;
    using Regulae.Generic;

    /// <summary>
    /// Measures how match cost scales with the number of rules in a ruleset. Each rule has a single
    /// integer condition, and the conditions given match only the rule with the largest priority
    /// number, so every rule is evaluated (worst case).
    /// </summary>
    [SkewnessColumn, KurtosisColumn]
    public class Benchmark5 : IBenchmark
    {
        private readonly DateTime matchDate = DateTime.Parse("2022-12-01");
        private IDictionary<ScalingConditions, object>? conditions;
        private IRulesEngine<ScalingRulesets, ScalingConditions>? genericRulesEngine;

        [ParamsAllValues]
        public EvaluationStrategies EvaluationStrategy { get; set; }

        [Params("in-memory")]
        public string? Provider { get; set; }

        [Params(10, 100, 1000, 10000)]
        public int RuleCount { get; set; }

        [Benchmark]
        public async Task RunAsync()
        {
            await this.genericRulesEngine!.MatchOneAsync(ScalingRulesets.Scaling, this.matchDate, this.conditions!);
        }

        [GlobalSetup]
        public async Task SetUpAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetDataSourceForBenchmark(this.Provider!, nameof(Benchmark5))
                .Configure(options =>
                {
                    options.UseEvaluationStrategy(this.EvaluationStrategy);
                })
                .Build();

            var genericRulesEngine = rulesEngine.MakeGeneric<ScalingRulesets, ScalingConditions>();
            await genericRulesEngine.CreateConditionAsync(ScalingConditions.Value, DataTypes.Integer);
            await genericRulesEngine.CreateRulesetAsync(ScalingRulesets.Scaling);

            for (var i = 0; i < this.RuleCount; i++)
            {
                var rule = Rule.Create<ScalingRulesets, ScalingConditions>($"Benchmark 5 - Rule {i}")
                    .InRuleset(ScalingRulesets.Scaling)
                    .SetContent(i)
                    .Since("2000-01-01")
                    .ApplyWhen(ScalingConditions.Value, Operators.Equal, i)
                    .Build().Rule;

                await genericRulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtLargestNumber);
            }

            this.conditions = new Dictionary<ScalingConditions, object>
            {
                { ScalingConditions.Value, this.RuleCount - 1 },
            };
            this.genericRulesEngine = genericRulesEngine;
        }

        [GlobalCleanup]
        public async Task TearDownAsync()
        {
            await Extensions.TearDownProviderAsync(this.Provider!, nameof(Benchmark5));
            this.genericRulesEngine = null;
        }
    }
}
