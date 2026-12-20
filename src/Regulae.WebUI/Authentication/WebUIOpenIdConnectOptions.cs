namespace Regulae.WebUI.Authentication
{
    using System;
    using System.Collections.Generic;
    using Microsoft.AspNetCore.Authentication.OpenIdConnect;

    /// <summary>
    /// Settings for signing in to the Web UI with an OpenID Connect provider (Entra ID, Keycloak,
    /// Auth0, Okta, Google, Zitadel and others).
    /// </summary>
    public sealed class WebUIOpenIdConnectOptions
    {
        /// <summary>
        /// Gets or sets the provider's authority (issuer) URL.
        /// </summary>
        public string Authority { get; set; }

        /// <summary>
        /// Gets or sets the callback path the provider redirects to after sign-in.
        /// </summary>
        public string CallbackPath { get; set; } = "/regulae-ui/signin-oidc";

        /// <summary>
        /// Gets or sets the client id registered at the provider.
        /// </summary>
        public string ClientId { get; set; }

        /// <summary>
        /// Gets or sets the client secret, if the client is confidential. Keep it out of source control.
        /// </summary>
        public string ClientSecret { get; set; }

        /// <summary>
        /// Gets or sets an action to configure anything else on the underlying ASP.NET Core
        /// <see cref="OpenIdConnectOptions"/> (events, extra parameters). Runs last.
        /// </summary>
        public Action<OpenIdConnectOptions> Configure { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to load more claims from the user info endpoint.
        /// </summary>
        public bool GetClaimsFromUserInfoEndpoint { get; set; } = true;

        /// <summary>
        /// Gets or sets the claim that holds the user's name.
        /// </summary>
        public string NameClaimType { get; set; } = "name";

        /// <summary>
        /// Gets or sets a value indicating whether the provider's metadata must be served over HTTPS.
        /// Only turn it off for local development.
        /// </summary>
        public bool RequireHttpsMetadata { get; set; } = true;

        /// <summary>
        /// Gets or sets the claim that holds the user's roles, used by role grants.
        /// </summary>
        public string RoleClaimType { get; set; } = "roles";

        /// <summary>
        /// Gets or sets the scopes requested. <c>openid</c> is always requested.
        /// </summary>
        public IList<string> Scopes { get; set; } = new List<string> { "openid", "profile", "email" };

        /// <summary>
        /// Gets or sets the callback path the provider redirects to after sign-out.
        /// </summary>
        public string SignedOutCallbackPath { get; set; } = "/regulae-ui/signout-callback-oidc";
    }
}
