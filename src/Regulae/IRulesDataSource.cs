namespace Regulae
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>
    /// Exposes the interface contract for a rules data source.
    /// </summary>
    public interface IRulesDataSource
    {
        /// <summary>
        /// Creates a new condition on the data source.
        /// </summary>
        /// <param name="name">The condition.</param>
        /// <param name="dataType">Type of the data.</param>
        /// <returns></returns>
        ValueTask CreateConditionAsync(string name, DataTypes dataType);

        /// <summary>
        /// Creates a new ruleset on the data source.
        /// </summary>
        /// <param name="name">the ruleset name.</param>
        /// <returns></returns>
        ValueTask CreateRulesetAsync(string name);

        /// <summary>
        /// Gets the conditions from the data source.
        /// </summary>
        /// <returns></returns>
        ValueTask<IReadOnlyDictionary<string, Condition>> GetConditionsAsync();

        /// <summary>
        /// Gets the rules categorized with specified <paramref name="ruleset"/> between <paramref
        /// name="dateBegin"/> and <paramref name="dateEnd"/>.
        /// </summary>
        /// <param name="ruleset">the ruleset categorization.</param>
        /// <param name="dateBegin">the filtering begin date.</param>
        /// <param name="dateEnd">the filtering end date.</param>
        /// <returns></returns>
        ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(string ruleset, DateTime dateBegin, DateTime dateEnd);

        /// <summary>
        /// Gets the rules filtered by specified arguments.
        /// </summary>
        /// <param name="rulesFilterArgs">The rules filter arguments.</param>
        /// <returns></returns>
        ValueTask<IReadOnlyCollection<Rule>> GetRulesByAsync(RulesFilterArgs rulesFilterArgs);

        /// <summary>
        /// Gets the rulesets from the data source.
        /// </summary>
        /// <returns></returns>
        ValueTask<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync();

        /// <summary>
        /// Saves a set of changes to the rules of a ruleset. The data source manages its own
        /// transaction, and must save all the changes or none of them whenever the underlying
        /// database is able to. If priorities must be unique, the safe order is: all the priority
        /// changes in a single statement, then the updated rules, and then the new rules.
        /// </summary>
        /// <param name="batch">The changes to save.</param>
        /// <returns></returns>
        /// <exception cref="RulesConflictException">
        /// A new priority is already used by a rule that is not in the batch, because the ruleset
        /// was changed in the meantime. The rules engine reads the ruleset again and retries.
        /// </exception>
        ValueTask SaveRulesAsync(RulesBatch batch);
    }
}