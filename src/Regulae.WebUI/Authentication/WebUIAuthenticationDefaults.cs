namespace Regulae.WebUI.Authentication
{
    /// <summary>
    /// Names used by the Web UI authentication.
    /// </summary>
    public static class WebUIAuthenticationDefaults
    {
        /// <summary>
        /// The Web UI's cookie authentication scheme (OpenID Connect mode).
        /// </summary>
        public const string CookieScheme = "Regulae.WebUI.Cookies";

        /// <summary>
        /// The Web UI's OpenID Connect authentication scheme.
        /// </summary>
        public const string OpenIdConnectScheme = "Regulae.WebUI.Oidc";

        /// <summary>
        /// The authorization policy applied to the Web UI endpoints when authentication is on.
        /// </summary>
        public const string PolicyName = "Regulae.WebUI";

        /// <summary>
        /// The sign-in path.
        /// </summary>
        public const string LoginPath = "/regulae-ui/account/login";

        /// <summary>
        /// The sign-out path (POST, with an antiforgery token).
        /// </summary>
        public const string LogoutPath = "/regulae-ui/account/logout";

        /// <summary>
        /// The page shown when the sign-in provider can't be reached. It is one of the Web UI's static assets.
        /// </summary>
        public const string SignInUnavailablePath = "/regulae-ui/sign-in-unavailable.html";
    }
}
