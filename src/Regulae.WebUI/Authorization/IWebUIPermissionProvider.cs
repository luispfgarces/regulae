namespace Regulae.WebUI.Authorization
{
    using System.Security.Claims;
    using System.Threading.Tasks;

    /// <summary>
    /// Provides the actions a user is allowed to perform on the Web UI. Register your own
    /// implementation to keep permissions elsewhere (a database, an external policy engine).
    /// </summary>
    public interface IWebUIPermissionProvider
    {
        /// <summary>
        /// Gets the actions allowed for the user on a rules engine instance, or on one of its rulesets.
        /// </summary>
        /// <param name="user">The user. Anonymous visitors have an unauthenticated identity.</param>
        /// <param name="instance">The rules engine instance name, as registered on the Web UI.</param>
        /// <param name="ruleset">
        /// The ruleset name, or <c>null</c> when asking for instance scoped actions only.
        /// </param>
        /// <returns>The allowed actions.</returns>
        ValueTask<WebUIActions> GetAllowedActionsAsync(ClaimsPrincipal user, string instance, string ruleset);
    }
}
