namespace Regulae.Evaluation.Compiled
{
    using System;
    using System.Collections.Generic;
    using Regulae;

    /// <summary>
    /// The compiled delegates of a condition tree, one for each match mode.
    /// </summary>
    internal sealed class CompiledConditions
    {
        public CompiledConditions(
            Func<IDictionary<string, Operand>, bool> matchDelegate,
            Func<IDictionary<string, Operand>, bool> searchDelegate)
        {
            this.MatchDelegate = matchDelegate;
            this.SearchDelegate = searchDelegate;
        }

        public Func<IDictionary<string, Operand>, bool> MatchDelegate { get; }

        public Func<IDictionary<string, Operand>, bool> SearchDelegate { get; }
    }
}
