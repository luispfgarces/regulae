namespace Regulae.WebUI.Authorization
{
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
        /// <param name="context">The user, the instance and, optionally, the ruleset.</param>
        /// <returns>The allowed actions.</returns>
        ValueTask<WebUIActions> GetAllowedActionsAsync(WebUIPermissionContext context);
    }
}
