namespace Regulae.WebUI.Authentication
{
    using System;
    using System.Linq;
    using Microsoft.AspNetCore.Antiforgery;
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// Maps the Web UI sign-in and sign-out endpoints.
    /// </summary>
    internal static class WebUIAuthenticationEndpoints
    {
        private const string HomePath = "/regulae-ui";

        private const string SignInUnavailablePage = """
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>Sign-in unavailable</title>
            </head>
            <body style="font-family: system-ui, sans-serif; max-width: 36rem; margin: 4rem auto; padding: 0 1rem; color: #212529;">
                <h1 style="font-size: 1.5rem;">Sign-in is temporarily unavailable</h1>
                <p>The sign-in service can't be reached right now. Please try again in a few minutes.</p>
                <p><a href="/regulae-ui">Back to the Web UI</a></p>
            </body>
            </html>
            """;

        public static void MapRegulaeWebUIAccountEndpoints(this IEndpointRouteBuilder endpoints, WebUIAuthenticationOptions options)
        {
            if (options.Mode == WebUIAuthenticationModes.None)
            {
                return;
            }

            if (options.Mode == WebUIAuthenticationModes.Host)
            {
                var challengeSchemes = options.HostSchemes.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();
                endpoints.MapGet(WebUIAuthenticationDefaults.LoginPath, (string returnUrl) =>
                    Results.Challenge(new AuthenticationProperties { RedirectUri = ToLocalPath(returnUrl) }, challengeSchemes))
                    .AllowAnonymous();
                return;
            }

            endpoints.MapGet(WebUIAuthenticationDefaults.LoginPath, async (HttpContext httpContext, string returnUrl, ILoggerFactory loggerFactory) =>
            {
                try
                {
                    // Challenging contacts the provider (discovery, pushed authorization), so it can fail.
                    await httpContext.ChallengeAsync(
                        WebUIAuthenticationDefaults.OpenIdConnectScheme,
                        new AuthenticationProperties { RedirectUri = ToLocalPath(returnUrl) }).ConfigureAwait(false);
                }
                catch (Exception ex) when (!httpContext.Response.HasStarted && !httpContext.RequestAborted.IsCancellationRequested)
                {
                    loggerFactory.CreateLogger(typeof(WebUIAuthenticationEndpoints))
                        .LogError(ex, "Signing in to the Regulae Web UI failed: the OpenID Connect provider could not be reached.");
                    httpContext.Response.Redirect(WebUIAuthenticationDefaults.SignInUnavailablePath);
                }
            })
            .AllowAnonymous();

            endpoints.MapGet(WebUIAuthenticationDefaults.SignInUnavailablePath, () => Results.Content(SignInUnavailablePage, "text/html; charset=utf-8", statusCode: StatusCodes.Status503ServiceUnavailable))
                .AllowAnonymous();

            // POST with an antiforgery token, so another site cannot sign users out.
            endpoints.MapPost(WebUIAuthenticationDefaults.LogoutPath, async (HttpContext httpContext, IAntiforgery antiforgery, ILoggerFactory loggerFactory) =>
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
                try
                {
                    await httpContext.SignOutAsync(WebUIAuthenticationDefaults.OpenIdConnectScheme, new AuthenticationProperties { RedirectUri = HomePath }).ConfigureAwait(false);
                }
                catch (Exception ex) when (!httpContext.Response.HasStarted && !httpContext.RequestAborted.IsCancellationRequested)
                {
                    // The user is already signed out of the Web UI; only the provider's session is left.
                    loggerFactory.CreateLogger(typeof(WebUIAuthenticationEndpoints))
                        .LogWarning(ex, "Signed out of the Regulae Web UI, but the OpenID Connect provider could not be reached to end its session.");
                    httpContext.Response.Redirect(HomePath);
                }

                return Results.Empty;
            })
            .AllowAnonymous()
            .DisableAntiforgery();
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
