namespace Regulae.WebUI.Authorization
{
    using System.Security.Claims;
    using System.Threading.Tasks;

    /// <summary>
    /// Allows every action to everyone. Used when no authorization is configured, which keeps the
    /// Web UI anonymous and open by default.
    /// </summary>
    internal sealed class AllowAllPermissionProvider : IWebUIPermissionProvider
    {
        public static AllowAllPermissionProvider Instance { get; } = new AllowAllPermissionProvider();

        public ValueTask<WebUIActions> GetAllowedActionsAsync(ClaimsPrincipal user, string instance, string ruleset)
            => new(WebUIActions.All);
    }
}
