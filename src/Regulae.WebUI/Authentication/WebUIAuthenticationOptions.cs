namespace Regulae.WebUI.Authentication
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The Regulae Web UI authentication options.
    /// </summary>
    public sealed class WebUIAuthenticationOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether anonymous visitors can open the Web UI. When
        /// <c>false</c> (the default), they are sent to sign in. When <c>true</c>, they get only
        /// the actions of grants made to anonymous users, and can sign in for more.
        /// </summary>
        public bool AllowAnonymous { get; set; }

        /// <summary>
        /// Gets or sets the host's authentication schemes to use in <see cref="WebUIAuthenticationModes.Host"/>
        /// mode. Empty means the host's default scheme.
        /// </summary>
        public IList<string> HostSchemes { get; set; } = new List<string>();

        /// <summary>
        /// Gets or sets how users sign in. Defaults to <see cref="WebUIAuthenticationModes.None"/>.
        /// </summary>
        public WebUIAuthenticationModes Mode { get; set; } = WebUIAuthenticationModes.None;

        /// <summary>
        /// Gets the OpenID Connect settings, used in <see cref="WebUIAuthenticationModes.OpenIdConnect"/> mode.
        /// </summary>
        public WebUIOpenIdConnectOptions OpenIdConnect { get; set; } = new WebUIOpenIdConnectOptions();

        /// <summary>
        /// Gets or sets how long a sign-in lasts without activity, in OpenID Connect mode.
        /// </summary>
        public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromHours(8);

        /// <summary>
        /// Switches to <see cref="WebUIAuthenticationModes.OpenIdConnect"/> mode.
        /// </summary>
        /// <param name="configure">The OpenID Connect settings.</param>
        /// <returns>The options, for chaining.</returns>
        public WebUIAuthenticationOptions UseOpenIdConnect(Action<WebUIOpenIdConnectOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            this.Mode = WebUIAuthenticationModes.OpenIdConnect;
            configure(this.OpenIdConnect);
            return this;
        }

        /// <summary>
        /// Switches to <see cref="WebUIAuthenticationModes.Host"/> mode, using the host's own sign-in.
        /// </summary>
        /// <param name="schemes">The host's authentication schemes; none means the default scheme.</param>
        /// <returns>The options, for chaining.</returns>
        public WebUIAuthenticationOptions UseHostAuthentication(params string[] schemes)
        {
            this.Mode = WebUIAuthenticationModes.Host;
            foreach (var scheme in schemes ?? Array.Empty<string>())
            {
                this.HostSchemes.Add(scheme);
            }

            return this;
        }
    }
}
