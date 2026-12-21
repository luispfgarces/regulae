namespace Regulae.WebUI.Authorization
{
    using System;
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
        /// <param name="context">The user, the instance and, optionally, the ruleset.</param>
        /// <param name="actions">The actions that must all be allowed.</param>
        /// <returns><c>true</c> when every action is allowed; otherwise, <c>false</c>.</returns>
        public static async ValueTask<bool> IsAllowedAsync(
            this IWebUIPermissionProvider permissionProvider,
            WebUIPermissionContext context,
            WebUIActions actions)
        {
            ArgumentNullException.ThrowIfNull(permissionProvider);

            if (actions == WebUIActions.None)
            {
                return false;
            }

            var allowed = await permissionProvider.GetAllowedActionsAsync(context).ConfigureAwait(false);
            return (allowed & actions) == actions;
        }
    }
}
