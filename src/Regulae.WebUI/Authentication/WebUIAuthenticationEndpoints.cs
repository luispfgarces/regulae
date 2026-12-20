namespace Regulae.WebUI.Authentication
{
    using System;
    using System.Linq;
    using Microsoft.AspNetCore.Antiforgery;
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Routing;

    /// <summary>
    /// Maps the Web UI sign-in and sign-out endpoints.
    /// </summary>
    internal static class WebUIAuthenticationEndpoints
    {
        private const string HomePath = "/regulae-ui";

        public static void MapRegulaeWebUIAccountEndpoints(this IEndpointRouteBuilder endpoints, WebUIAuthenticationOptions options)
        {
            if (options.Mode == WebUIAuthenticationModes.None)
            {
                return;
            }

            var challengeSchemes = options.Mode == WebUIAuthenticationModes.OpenIdConnect
                ? new[] { WebUIAuthenticationDefaults.OpenIdConnectScheme }
                : options.HostSchemes.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();

            endpoints.MapGet(WebUIAuthenticationDefaults.LoginPath, (string returnUrl) =>
                Results.Challenge(new AuthenticationProperties { RedirectUri = ToLocalPath(returnUrl) }, challengeSchemes))
                .AllowAnonymous();

            if (options.Mode == WebUIAuthenticationModes.OpenIdConnect)
            {
                // POST with an antiforgery token, so another site cannot sign users out.
                endpoints.MapPost(WebUIAuthenticationDefaults.LogoutPath, async (HttpContext httpContext, IAntiforgery antiforgery) =>
                {
                    // The endpoint is anonymous, so it doesn't sign the user in. The antiforgery token was issued
                    // to the signed-in user, so the Web UI cookie is read first, or the token would never match.
                    var authentication = await httpContext.AuthenticateAsync(WebUIAuthenticationDefaults.CookieScheme).ConfigureAwait(false);
                    if (authentication.Succeeded)
                    {
                        httpContext.User = authentication.Principal;
                    }

                    // The endpoint binds no form, so the token is checked here explicitly.
                    if (!await antiforgery.IsRequestValidAsync(httpContext).ConfigureAwait(false))
                    {
                        return Results.BadRequest();
                    }

                    await httpContext.SignOutAsync(WebUIAuthenticationDefaults.CookieScheme).ConfigureAwait(false);
                    return Results.SignOut(new AuthenticationProperties { RedirectUri = HomePath }, new[] { WebUIAuthenticationDefaults.OpenIdConnectScheme });
                })
                .AllowAnonymous()
                .DisableAntiforgery();
            }
        }

        /// <summary>
        /// Keeps redirects on this site: only a local path is accepted, anything else goes home.
        /// </summary>
        internal static string ToLocalPath(string returnUrl)
        {
            if (string.IsNullOrEmpty(returnUrl)
                || returnUrl[0] != '/'
                || (returnUrl.Length > 1 && (returnUrl[1] == '/' || returnUrl[1] == '\\'))
                || returnUrl.Contains('\r', StringComparison.Ordinal)
                || returnUrl.Contains('\n', StringComparison.Ordinal))
            {
                return HomePath;
            }

            return returnUrl;
        }
    }
}
