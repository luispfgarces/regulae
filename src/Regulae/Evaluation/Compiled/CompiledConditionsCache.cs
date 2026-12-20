namespace Regulae.Evaluation.Compiled
{
    using System;
    using System.Collections.Concurrent;
    using System.Runtime.CompilerServices;
    using Regulae;
    using Regulae.Evaluation;

    /// <summary>
    /// Caches compiled condition trees, so that each is compiled once and reused across matches.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Tier 1 keys by condition node instance, for when rules are reused (e.g. by the in-memory
    /// data source or the cache middleware). Its entries are released together with the nodes.
    /// </para>
    /// <para>
    /// Tier 2 keys by condition tree content, for data sources that build new rule instances on
    /// every fetch. Keying by content means a changed rule simply gets new entries, so there is
    /// nothing to invalidate. Tier 2 is size-limited, and cleared when full.
    /// </para>
    /// </remarks>
    internal sealed class CompiledConditionsCache
    {
        internal const long EstimatedEntrySizeBytes = 10 * 1024;
        internal const int MaximumAutomaticMaxEntries = 100_000;
        internal const int MinimumAutomaticMaxEntries = 1_000;
        private const double AvailableMemoryFraction = 0.02;

        private readonly ConcurrentDictionary<IConditionNode, Lazy<CompiledConditions>> byContent;
        private readonly ConditionalWeakTable<IConditionNode, CompiledConditions> byInstance;
        private readonly IRuleConditionsExpressionBuilder ruleConditionsExpressionBuilder;

        public CompiledConditionsCache(
            IRuleConditionsExpressionBuilder ruleConditionsExpressionBuilder,
            CompiledConditionsCacheOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            this.ruleConditionsExpressionBuilder = ruleConditionsExpressionBuilder ?? throw new ArgumentNullException(nameof(ruleConditionsExpressionBuilder));
            this.MaxEntries = options.MaxEntries ?? ComputeMaxEntries(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
            this.byContent = new ConcurrentDictionary<IConditionNode, Lazy<CompiledConditions>>(ConditionNodeStructuralComparer.Instance);
            this.byInstance = new ConditionalWeakTable<IConditionNode, CompiledConditions>();
        }

        public int MaxEntries { get; }

        internal int ContentEntriesCount => this.byContent.Count;

        public CompiledConditions GetOrCompile(IConditionNode conditionNode)
        {
            ArgumentNullException.ThrowIfNull(conditionNode);

            if (this.byInstance.TryGetValue(conditionNode, out var compiledConditions))
            {
                return compiledConditions;
            }

            if (!this.byContent.TryGetValue(conditionNode, out var lazyCompiledConditions))
            {
                if (this.byContent.Count >= this.MaxEntries)
                {
                    this.byContent.Clear();
                }

                lazyCompiledConditions = this.byContent.GetOrAdd(
                    conditionNode,
                    node => new Lazy<CompiledConditions>(() => this.Compile(node)));
            }

            try
            {
                compiledConditions = lazyCompiledConditions.Value;
            }
            catch
            {
                // Do not keep failed compilations around, so that the error is raised again on
                // the next attempt.
                _ = this.byContent.TryRemove(new(conditionNode, lazyCompiledConditions));
                throw;
            }

            _ = this.byInstance.TryAdd(conditionNode, compiledConditions);
            return compiledConditions;
        }

        internal static int ComputeMaxEntries(long totalAvailableMemoryBytes)
        {
            var maxEntries = (long)(totalAvailableMemoryBytes * AvailableMemoryFraction) / EstimatedEntrySizeBytes;
            return (int)Math.Clamp(maxEntries, MinimumAutomaticMaxEntries, MaximumAutomaticMaxEntries);
        }

        private CompiledConditions Compile(IConditionNode conditionNode)
        {
            var matchDelegate = this.ruleConditionsExpressionBuilder.BuildExpression(conditionNode, MatchModes.Exact).Compile();
            var searchDelegate = this.ruleConditionsExpressionBuilder.BuildExpression(conditionNode, MatchModes.Search).Compile();
            return new CompiledConditions(matchDelegate, searchDelegate);
        }
    }
}
