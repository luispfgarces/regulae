namespace Regulae.WebUI.Authentication
{
    /// <summary>
    /// How the Regulae Web UI signs users in.
    /// </summary>
    public enum WebUIAuthenticationModes
    {
        /// <summary>
        /// Nobody signs in: every visitor is anonymous. The default.
        /// </summary>
        None = 0,

        /// <summary>
        /// The host application's own authentication signs users in; the Web UI uses its schemes.
        /// </summary>
        Host = 1,

        /// <summary>
        /// The Web UI signs users in with an OpenID Connect provider, on schemes of its own that
        /// do not change how the rest of the host authenticates.
        /// </summary>
        OpenIdConnect = 2,
    }
}
