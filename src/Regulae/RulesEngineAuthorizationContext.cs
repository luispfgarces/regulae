namespace Regulae
{
    /// <summary>
    /// Describes an operation to authorize through an <see cref="IRulesEngineAuthorizer"/>. It is a
    /// struct, so checks don't allocate, and new members can be added as authorization grows.
    /// </summary>
    public readonly struct RulesEngineAuthorizationContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RulesEngineAuthorizationContext"/> struct.
        /// </summary>
        /// <param name="operation">The operation.</param>
        /// <param name="ruleset">The ruleset name.</param>
        public RulesEngineAuthorizationContext(RulesEngineOperations operation, string ruleset)
        {
            this.Operation = operation;
            this.Ruleset = ruleset;
        }

        /// <summary>
        /// Gets the operation.
        /// </summary>
        public RulesEngineOperations Operation { get; }

        /// <summary>
        /// Gets the ruleset name.
        /// </summary>
        public string Ruleset { get; }
    }
}
