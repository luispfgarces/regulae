namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The Web UI authorization options: the permission grants. Anything not granted is denied.
    /// </summary>
    public sealed class WebUIAuthorizationOptions
    {
        /// <summary>
        /// Gets or sets the permission grants.
        /// </summary>
        public IList<WebUIPermissionGrant> Grants { get; set; } = new List<WebUIPermissionGrant>();

        /// <summary>
        /// Adds a permission grant configured through a builder.
        /// </summary>
        /// <param name="grantAction">The grant configuration action.</param>
        /// <returns>The options, for chaining.</returns>
        public WebUIAuthorizationOptions Grant(Action<WebUIGrantBuilder> grantAction)
        {
            ArgumentNullException.ThrowIfNull(grantAction);

            var builder = new WebUIGrantBuilder();
            grantAction(builder);
            this.Grants.Add(builder.Build());
            return this;
        }
    }
}
