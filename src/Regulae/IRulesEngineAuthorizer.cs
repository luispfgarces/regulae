namespace Regulae
{
    using System.Threading.Tasks;

    /// <summary>
    /// Decides whether the current caller may perform an operation on a ruleset. An implementation is
    /// bound to one caller, so it knows nothing about how that caller is identified.
    /// </summary>
    /// <remarks>
    /// RQL checks it (through <c>RqlOptions.Authorizer</c>) before reaching the rules engine, and reports a
    /// denial as a regular RQL error. A denial is an expected outcome, so implementations return
    /// <c>false</c> instead of throwing.
    /// </remarks>
    public interface IRulesEngineAuthorizer
    {
        /// <summary>
        /// Determines whether the operation described by the context is authorized.
        /// </summary>
        /// <param name="context">The operation and the ruleset it applies to.</param>
        /// <returns><c>true</c> if the operation is authorized; otherwise, <c>false</c>.</returns>
        ValueTask<bool> IsAuthorizedAsync(RulesEngineAuthorizationContext context);
    }
}
