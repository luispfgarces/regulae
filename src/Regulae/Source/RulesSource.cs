namespace Regulae.Source
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Regulae;

    internal sealed class RulesSource : IRulesSource
    {
        private readonly CreateConditionDelegate createConditionDelegate;
        private readonly CreateRulesetDelegate createRulesetDelegate;
        private readonly GetConditionsDelegate getConditionsDelegate;
        private readonly GetRulesDelegate getRulesDelegate;
        private readonly GetRulesetsDelegate getRulesetsDelegate;
        private readonly GetRulesFilteredDelegate getRulesFilteredDelegate;
        private readonly SaveRulesDelegate saveRulesDelegate;

        public RulesSource(
            IRulesDataSource rulesDataSource,
            IEnumerable<IRulesSourceMiddleware> middlewares)
        {
            var middlewaresLinkedList = new LinkedList<IRulesSourceMiddleware>(middlewares);
            this.createConditionDelegate = CreateCreateConditionPipelineDelegate(rulesDataSource, middlewaresLinkedList);
            this.createRulesetDelegate = CreateCreateRulesetPipelineDelegate(rulesDataSource, middlewaresLinkedList);
            this.getConditionsDelegate = CreateGetConditionsPipelineDelegate(rulesDataSource, middlewaresLinkedList);
            this.getRulesetsDelegate = CreateGetRulesetsPipelineDelegate(rulesDataSource, middlewaresLinkedList);
            this.getRulesDelegate = CreateGetRulesPipelineDelegate(rulesDataSource, middlewaresLinkedList);
            this.getRulesFilteredDelegate = CreateGetRulesFilteredPipelineDelegate(rulesDataSource, middlewaresLinkedList);
            this.saveRulesDelegate = CreateSaveRulesPipelineDelegate(rulesDataSource, middlewaresLinkedList);
        }

        public ValueTask CreateConditionAsync(CreateConditionArgs args)
        {
            return this.createConditionDelegate(args);
        }

        public ValueTask CreateRulesetAsync(CreateRulesetArgs args)
        {
            return this.createRulesetDelegate(args);
        }

        public ValueTask<IReadOnlyDictionary<string, Condition>> GetConditionsAsync(GetConditionsArgs args)
        {
            return this.getConditionsDelegate(args);
        }

        public ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(GetRulesArgs args)
        {
            return this.getRulesDelegate(args);
        }

        public ValueTask<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync(GetRulesetsArgs args)
        {
            return this.getRulesetsDelegate(args);
        }

        public ValueTask<IReadOnlyCollection<Rule>> GetRulesFilteredAsync(GetRulesFilteredArgs args)
        {
            return this.getRulesFilteredDelegate(args);
        }

        public ValueTask SaveRulesAsync(SaveRulesArgs args)
        {
            return this.saveRulesDelegate(args);
        }

        private static CreateConditionDelegate CreateCreateConditionPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            CreateConditionDelegate action = (args) => rulesDataSource.CreateConditionAsync(args.Name, args.DataType);

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleCreateConditionAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }

        private static CreateRulesetDelegate CreateCreateRulesetPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            CreateRulesetDelegate action = (args) => rulesDataSource.CreateRulesetAsync(args.Name);

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleCreateRulesetAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }

        private static GetConditionsDelegate CreateGetConditionsPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            GetConditionsDelegate action = (_) => rulesDataSource.GetConditionsAsync();

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleGetConditionsAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }

        private static GetRulesetsDelegate CreateGetRulesetsPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            GetRulesetsDelegate action = (_) => rulesDataSource.GetRulesetsAsync();

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleGetRulesetsAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }

        private static GetRulesFilteredDelegate CreateGetRulesFilteredPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            GetRulesFilteredDelegate action =
                (args) =>
                {
                    RulesFilterArgs rulesFilterArgs = new()
                    {
                        Ruleset = args.Ruleset,
                        Name = args.Name,
                        Priority = args.Priority,
                    };

                    return rulesDataSource.GetRulesByAsync(rulesFilterArgs);
                };

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleGetRulesFilteredAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }

        private static GetRulesDelegate CreateGetRulesPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            GetRulesDelegate action =
                (args)
                    => rulesDataSource.GetRulesAsync(args.Ruleset, args.DateBegin, args.DateEnd);

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleGetRulesAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }

        private static SaveRulesDelegate CreateSaveRulesPipelineDelegate(
            IRulesDataSource rulesDataSource,
            LinkedList<IRulesSourceMiddleware> middlewares)
        {
            SaveRulesDelegate action =
                (args) => rulesDataSource.SaveRulesAsync(args.Batch);

            if (middlewares.Count > 0)
            {
                var middlewareNode = middlewares.Last;

                while (middlewareNode is { })
                {
                    var middleware = middlewareNode.Value;
                    var immutableAction = action;
                    action = (args) => middleware.HandleSaveRulesAsync(args, immutableAction);

                    // Get previous middleware node.
                    middlewareNode = middlewareNode.Previous;
                }
            }

            return action;
        }
    }
}