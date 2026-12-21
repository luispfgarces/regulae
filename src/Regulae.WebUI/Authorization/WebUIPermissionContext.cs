namespace Regulae.WebUI.Authorization
{
    using System.Security.Claims;

    /// <summary>
    /// Describes whose permissions are asked for and where, for an <see cref="IWebUIPermissionProvider"/>.
    /// It is a struct, so checks don't allocate, and new members can be added as authorization grows.
    /// </summary>
    public readonly struct WebUIPermissionContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WebUIPermissionContext"/> struct.
        /// </summary>
        /// <param name="user">The user. Anonymous visitors have an unauthenticated identity.</param>
        /// <param name="instance">The rules engine instance name, as registered on the Web UI.</param>
        /// <param name="ruleset">The ruleset name, or <c>null</c> when asking for instance scoped actions only.</param>
        public WebUIPermissionContext(ClaimsPrincipal user, string instance, string ruleset = null)
        {
            this.User = user;
            this.Instance = instance;
            this.Ruleset = ruleset;
        }

        /// <summary>
        /// Gets the rules engine instance name, as registered on the Web UI.
        /// </summary>
        public string Instance { get; }

        /// <summary>
        /// Gets the ruleset name, or <c>null</c> when asking for instance scoped actions only.
        /// </summary>
        public string Ruleset { get; }

        /// <summary>
        /// Gets the user. Anonymous visitors have an unauthenticated identity.
        /// </summary>
        public ClaimsPrincipal User { get; }
    }
}
