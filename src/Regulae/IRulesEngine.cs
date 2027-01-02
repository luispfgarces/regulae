namespace Regulae
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>
    /// The engine that holds the logic to match and manage rules.
    /// </summary>
    public interface IRulesEngine
    {
        /// <summary>
        /// Gets the options.
        /// </summary>
        /// <value>The options.</value>
        IRulesEngineOptions Options { get; }

        /// <summary>
        /// Sets an existent inactive rule as active.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <returns>
        /// the operation result, containing success/failure indication and messages associated to
        /// errors occurred during the operation.
        /// </returns>
        /// <exception cref="ArgumentNullException">rule</exception>
        Task<OperationResult> ActivateRuleAsync(Rule rule);

        /// <summary>
        /// Adds a rule.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <param name="ruleAddPriorityOption">The rule add priority option.</param>
        /// <returns>
        /// the operation result, containing success/failure indication and messages associated to
        /// errors occurred during the operation.
        /// </returns>
        Task<OperationResult> AddRuleAsync(Rule rule, RuleAddPriorityOption ruleAddPriorityOption);

        /// <summary>
        /// Creates a condition.
        /// </summary>
        /// <param name="name">The condition name.</param>
        /// <param name="dataType">Type of the data.</param>
        /// <returns></returns>
        Task<OperationResult> CreateConditionAsync(string name, DataTypes dataType);

        /// <summary>
        /// Creates a ruleset.
        /// </summary>
        /// <param name="ruleset">the ruleset name.</param>
        /// <returns>
        /// the operation result, containing success/failure indication and messages associated to
        /// errors occurred during the operation.
        /// </returns>
        /// <exception cref="ArgumentNullException">ruleset</exception>
        Task<OperationResult> CreateRulesetAsync(string ruleset);

        /// <summary>
        /// Sets an existent active rule as inactive.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <returns>
        /// the operation result, containing success/failure indication and messages associated to
        /// errors occurred during the operation.
        /// </returns>
        Task<OperationResult> DeactivateRuleAsync(Rule rule);

        /// <summary>
        /// Gets the conditions.
        /// </summary>
        /// <returns>a collection of all conditions, including respective metadata.</returns>
        Task<IReadOnlyDictionary<string, Condition>> GetConditionsAsync();

        /// <summary>
        /// Gets the rulesets.
        /// </summary>
        /// <returns>a collection of all rulesets, including respective metadata.</returns>
        Task<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync();

        /// <summary>
        /// Get the unique conditions associated with rules of a specific ruleset.
        /// </summary>
        /// <param name="ruleset"></param>
        /// <param name="dateBegin"></param>
        /// <param name="dateEnd"></param>
        /// <remarks>
        /// <para>
        /// A set of rules is requested to rules data source and all conditions are fetched and a
        /// distinct collection of all conditions is returned.
        /// </para>
        /// </remarks>
        /// <returns>
        /// the distinct collection of all conditions present on the rules of the provided ruleset.
        /// </returns>
        Task<IReadOnlyCollection<string>> GetUniqueConditionsAsync(string ruleset, DateTime dateBegin, DateTime dateEnd);

        /// <summary>
        /// Provides all rule matches (if any) to the given <paramref name="ruleset"/> at the
        /// specified <paramref name="matchDateTime"/> and satisfying the supplied <paramref name="conditions"/>.
        /// </summary>
        /// <param name="ruleset"></param>
        /// <param name="matchDateTime"></param>
        /// <param name="conditions"></param>
        /// <remarks>
        /// <para>
        /// A set of rules is requested to rules data source and all conditions are evaluated
        /// against them to provide a set of matches.
        /// </para>
        /// <para>All rules matching supplied conditions are returned.</para>
        /// </remarks>
        /// <returns>the matched rule; otherwise, null.</returns>
        Task<IReadOnlyCollection<Rule>> MatchManyAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions);

        /// <summary>
        /// Provides a rule match (if any) to the given <paramref name="ruleset"/> at the specified
        /// <paramref name="matchDateTime"/> and satisfying the supplied <paramref name="conditions"/>.
        /// </summary>
        /// <param name="ruleset"></param>
        /// <param name="matchDateTime"></param>
        /// <param name="conditions"></param>
        /// <remarks>
        /// <para>
        /// A set of rules is requested to rules data source and all conditions are evaluated
        /// against them to provide a set of matches.
        /// </para>
        /// <para>
        /// If there's more than one match, a rule is selected based on the priority criteria and
        /// value: topmost selects the lowest priority number and bottommost selects highest priority.
        /// </para>
        /// </remarks>
        /// <returns>the matched rule; otherwise, null.</returns>
        Task<Rule> MatchOneAsync(string ruleset, DateTime matchDateTime, IDictionary<string, object> conditions);

        /// <summary>
        /// Changes the priorities of all the rules of the given <paramref name="ruleset"/> to follow
        /// the order of <paramref name="ruleNames"/>: the first rule gets priority 1, the second gets
        /// priority 2, and so on.
        /// </summary>
        /// <param name="ruleset">The ruleset.</param>
        /// <param name="ruleNames">
        /// The names of all the rules of the ruleset, including inactive ones, in the new order.
        /// </param>
        /// <remarks>
        /// All the priorities are saved together. Nothing is saved when the ruleset does not exist, or
        /// when a rule name is missing, repeated or unknown.
        /// </remarks>
        /// <returns>
        /// the operation result, containing success/failure indication and messages associated to
        /// errors occurred during the operation.
        /// </returns>
        /// <exception cref="ArgumentNullException">ruleset or ruleNames</exception>
        Task<OperationResult> ReorderRulesAsync(string ruleset, IReadOnlyList<string> ruleNames);

        /// <summary>
        /// Searches for rules that match on supplied <paramref name="searchArgs"/>.
        /// </summary>
        /// <param name="searchArgs"></param>
        /// <remarks>
        /// <para>
        /// Only the conditions supplied on input conditions are evaluated, the remaining conditions
        /// are ignored.
        /// </para>
        /// <para>
        /// Both active and inactive rules are returned, unless <paramref name="searchArgs"/> sets the
        /// active status to find.
        /// </para>
        /// </remarks>
        /// <returns>the set of rules matching the conditions.</returns>
        Task<IReadOnlyCollection<Rule>> SearchAsync(SearchArgs<string, string> searchArgs);

        /// <summary>
        /// Updates an existing rule. Only its priority, its date end and whether it is active can be
        /// changed. Any other difference to the existing rule is ignored.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <returns>
        /// the operation result, containing success/failure indication and messages associated to
        /// errors occurred during the operation.
        /// </returns>
        /// <exception cref="ArgumentNullException">rule</exception>
        Task<OperationResult> UpdateRuleAsync(Rule rule);
    }
}