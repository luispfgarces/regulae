namespace Regulae.Rql
{
    using System.Threading.Tasks;

    /// <summary>
    /// Decides whether the current caller may perform a RQL operation on a ruleset. The RQL engine
    /// checks it before reaching the rules engine, and reports a denial as a regular RQL error.
    /// </summary>
    public interface IRqlAuthorizer
    {
        /// <summary>
        /// Determines whether the operation is authorized on the given ruleset.
        /// </summary>
        /// <param name="operation">The operation.</param>
        /// <param name="ruleset">The ruleset name.</param>
        /// <returns><c>true</c> if the operation is authorized; otherwise, <c>false</c>.</returns>
        ValueTask<bool> IsAuthorizedAsync(RqlOperations operation, string ruleset);
    }
}
