namespace Regulae.Evaluation.Compiled
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Source;

    /// <summary>
    /// Compiles rule conditions when rules are added or updated. This warms up the
    /// <see cref="CompiledConditionsCache"/>, and makes rules whose conditions can't be compiled
    /// fail on add or update rather than on their first match. Rules and the data source are not
    /// changed: compiled conditions are kept only in the cache.
    /// </summary>
    internal sealed class CompilationRulesSourceMiddleware : IRulesSourceMiddleware
    {
        private readonly CompiledConditionsCache compiledConditionsCache;

        public CompilationRulesSourceMiddleware(CompiledConditionsCache compiledConditionsCache)
        {
            this.compiledConditionsCache = compiledConditionsCache;
        }

        public ValueTask HandleCreateConditionAsync(CreateConditionArgs args, CreateConditionDelegate next) => next(args);

        public ValueTask HandleCreateRulesetAsync(CreateRulesetArgs args, CreateRulesetDelegate next) => next(args);

        public ValueTask<IReadOnlyDictionary<string, Condition>> HandleGetConditionsAsync(GetConditionsArgs args, GetConditionsDelegate next) => next(args);

        public ValueTask<IReadOnlyCollection<Rule>> HandleGetRulesAsync(GetRulesArgs args, GetRulesDelegate next) => next(args);

        public ValueTask<IReadOnlyDictionary<string, Ruleset>> HandleGetRulesetsAsync(GetRulesetsArgs args, GetRulesetsDelegate next) => next(args);

        public ValueTask<IReadOnlyCollection<Rule>> HandleGetRulesFilteredAsync(GetRulesFilteredArgs args, GetRulesFilteredDelegate next) => next(args);

        public async ValueTask HandleSaveRulesAsync(
            SaveRulesArgs args,
            SaveRulesDelegate next)
        {
            // Rules for which only the priority changes keep their conditions, so there is nothing
            // to compile for them.
            foreach (var rule in args.Batch.RulesToUpdate)
            {
                this.Compile(rule);
            }

            foreach (var rule in args.Batch.RulesToAdd)
            {
                this.Compile(rule);
            }

            await next(args).ConfigureAwait(false);
        }

        private void Compile(Rule rule)
        {
            if (rule.RootCondition is { } rootCondition)
            {
                _ = this.compiledConditionsCache.GetOrCompile(rootCondition);
            }
        }
    }
}
