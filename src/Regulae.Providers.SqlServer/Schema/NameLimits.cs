namespace Regulae.Providers.SqlServer.Schema
{
    using System;

    /// <summary>
    /// The number of characters that fit in the name columns. Users can change the size of these
    /// columns, so the limits are read from the database.
    /// </summary>
    internal sealed record NameLimits(int Ruleset, int Condition, int Rule)
    {
        public void EnsureConditionFits(string name) => EnsureFits("condition", name, this.Condition, "Conditions");

        public void EnsureRuleFits(string name) => EnsureFits("rule", name, this.Rule, "Rules");

        public void EnsureRulesetFits(string name) => EnsureFits("ruleset", name, this.Ruleset, "Rulesets");

        private static void EnsureFits(string kind, string name, int limit, string table)
        {
            if (name.Length > limit)
            {
                throw new InvalidOperationException(
                    $"The {kind} name '{name}' has {name.Length} characters, but the Name column of the {table} table only fits {limit}.");
            }
        }
    }
}
