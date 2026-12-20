namespace Regulae.Evaluation.Compiled
{
    using System;
    using System.Collections.Generic;
    using Regulae;
    using Regulae.Evaluation;

    internal sealed class CompiledConditionsEvalEngine : IConditionsEvalEngine
    {
        private readonly CompiledConditionsCache compiledConditionsCache;
        private readonly IConditionsTreeAnalyzer conditionsTreeAnalyzer;

        public CompiledConditionsEvalEngine(
            IConditionsTreeAnalyzer conditionsTreeAnalyzer,
            CompiledConditionsCache compiledConditionsCache)
        {
            this.conditionsTreeAnalyzer = conditionsTreeAnalyzer;
            this.compiledConditionsCache = compiledConditionsCache;
        }

        public bool Eval(IConditionNode conditionNode, IDictionary<string, Operand> conditions, EvaluationOptions evaluationOptions)
        {
            if (evaluationOptions.ExcludeRulesWithoutSearchConditions && !this.conditionsTreeAnalyzer.AreAllSearchConditionsPresent(conditionNode, conditions))
            {
                return false;
            }

            var compiledConditions = this.compiledConditionsCache.GetOrCompile(conditionNode);

            var conditionFunc = evaluationOptions.MatchMode switch
            {
                MatchModes.Exact => compiledConditions.MatchDelegate,
                MatchModes.Search => compiledConditions.SearchDelegate,
                _ => throw new NotSupportedException($"Match mode '{evaluationOptions.MatchMode}' is not supported."),
            };

            return conditionFunc(conditions);
        }
    }
}
