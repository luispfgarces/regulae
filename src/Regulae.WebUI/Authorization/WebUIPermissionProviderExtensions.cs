namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Security.Claims;
    using System.Threading.Tasks;

    /// <summary>
    /// Extensions for <see cref="IWebUIPermissionProvider"/>.
    /// </summary>
    public static class WebUIPermissionProviderExtensions
    {
        /// <summary>
        /// Determines whether the user is allowed to perform all of the given actions.
        /// </summary>
        /// <param name="permissionProvider">The permission provider.</param>
        /// <param name="user">The user.</param>
        /// <param name="actions">The actions that must all be allowed.</param>
        /// <param name="instance">The rules engine instance name.</param>
        /// <param name="ruleset">The ruleset name, or <c>null</c> for instance scoped actions.</param>
        /// <returns><c>true</c> when every action is allowed; otherwise, <c>false</c>.</returns>
        public static async ValueTask<bool> IsAllowedAsync(
            this IWebUIPermissionProvider permissionProvider,
            ClaimsPrincipal user,
            WebUIActions actions,
            string instance,
            string ruleset = null)
        {
            ArgumentNullException.ThrowIfNull(permissionProvider);

            if (actions == WebUIActions.None)
            {
                return false;
            }

            var allowed = await permissionProvider.GetAllowedActionsAsync(user, instance, ruleset).ConfigureAwait(false);
            return (allowed & actions) == actions;
        }
    }
}
