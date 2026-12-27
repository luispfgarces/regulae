namespace Regulae.WebUI.Authentication
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.Authentication.Cookies;
    using Microsoft.AspNetCore.Authentication.OpenIdConnect;
    using Microsoft.AspNetCore.Http;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// Registers the services for the chosen Web UI authentication mode.
    /// </summary>
    internal static class WebUIAuthenticationRegistration
    {
        public static void AddRegulaeWebUIAuthenticationServices(this IServiceCollection services, WebUIAuthenticationOptions options)
        {
            Validate(options);

            services.RemoveAll<WebUIAuthenticationOptions>();
            services.AddSingleton(options);

            if (options.Mode == WebUIAuthenticationModes.None)
            {
                return;
            }

            var schemes = options.Mode == WebUIAuthenticationModes.OpenIdConnect
                ? new[] { WebUIAuthenticationDefaults.CookieScheme }
                : options.HostSchemes.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();

            services.AddAuthorization(authorizationOptions => authorizationOptions.AddPolicy(WebUIAuthenticationDefaults.PolicyName, policy =>
            {
                if (schemes.Length > 0)
                {
                    policy.AddAuthenticationSchemes(schemes);
                }

                if (options.AllowAnonymous)
                {
                    // Still authenticates (so signed-in users are recognized) but lets anonymous visitors in.
                    policy.RequireAssertion(_ => true);
                }
                else
                {
                    policy.RequireAuthenticatedUser();
                }
            }));

            if (options.Mode == WebUIAuthenticationModes.OpenIdConnect)
            {
                AddOpenIdConnect(services, options);
            }
        }

        internal static void Validate(WebUIAuthenticationOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            var errors = new List<string>();
            if (!Enum.IsDefined(options.Mode))
            {
                errors.Add($"unknown mode '{options.Mode}'.");
            }

            if (options.Mode == WebUIAuthenticationModes.OpenIdConnect)
            {
                var oidc = options.OpenIdConnect;
                if (oidc is null)
                {
                    errors.Add("OpenIdConnect settings are required in OpenIdConnect mode.");
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(oidc.Authority) || !Uri.TryCreate(oidc.Authority, UriKind.Absolute, out _))
                    {
                        errors.Add("OpenIdConnect.Authority must be an absolute URL.");
                    }

                    if (string.IsNullOrWhiteSpace(oidc.ClientId))
                    {
                        errors.Add("OpenIdConnect.ClientId is required.");
                    }
                }
            }

            if (options.SessionLifetime <= TimeSpan.Zero)
            {
                errors.Add("SessionLifetime must be positive.");
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "The Regulae Web UI authentication configuration is invalid:" + Environment.NewLine + " - " + string.Join(Environment.NewLine + " - ", errors));
            }
        }

        private static void AddOpenIdConnect(IServiceCollection services, WebUIAuthenticationOptions options)
        {
            var oidc = options.OpenIdConnect;

            // Named schemes only: the host's default schemes are left untouched.
            services.AddAuthentication()
                .AddCookie(WebUIAuthenticationDefaults.CookieScheme, cookie =>
                {
                    cookie.Cookie.Name = ".Regulae.WebUI";

                    // The Blazor circuit connects on /_blazor, so the cookie must reach the root path.
                    cookie.Cookie.Path = "/";
                    cookie.Cookie.HttpOnly = true;
                    cookie.Cookie.SameSite = SameSiteMode.Lax;
                    cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    cookie.ExpireTimeSpan = options.SessionLifetime;
                    cookie.SlidingExpiration = true;

                    // Sign-in always goes through the login endpoint, which shows a friendly page when
                    // the provider can't be reached instead of failing the request.
                    cookie.LoginPath = WebUIAuthenticationDefaults.LoginPath;
                    cookie.ReturnUrlParameter = "returnUrl";
                })
                .AddOpenIdConnect(WebUIAuthenticationDefaults.OpenIdConnectScheme, openIdConnect =>
                {
                    openIdConnect.SignInScheme = WebUIAuthenticationDefaults.CookieScheme;
                    openIdConnect.Authority = oidc.Authority;
                    openIdConnect.ClientId = oidc.ClientId;
                    openIdConnect.ClientSecret = oidc.ClientSecret;
                    openIdConnect.ResponseType = "code";
                    openIdConnect.UsePkce = true;
                    openIdConnect.CallbackPath = oidc.CallbackPath;
                    openIdConnect.SignedOutCallbackPath = oidc.SignedOutCallbackPath;
                    openIdConnect.SignedOutRedirectUri = "/regulae-ui";
                    openIdConnect.RequireHttpsMetadata = oidc.RequireHttpsMetadata;
                    openIdConnect.GetClaimsFromUserInfoEndpoint = oidc.GetClaimsFromUserInfoEndpoint;
                    // Keeps the id token (in the encrypted cookie) so sign-out can send it as
                    // id_token_hint; providers then end their session without asking again.
                    openIdConnect.SaveTokens = true;

                    // Keep the provider's claim names (roles, groups, name) as they are, so grants match them.
                    openIdConnect.MapInboundClaims = false;
                    openIdConnect.TokenValidationParameters.NameClaimType = oidc.NameClaimType;
                    openIdConnect.TokenValidationParameters.RoleClaimType = oidc.RoleClaimType;

                    openIdConnect.Scope.Clear();
                    openIdConnect.Scope.Add("openid");
                    foreach (var scope in oidc.Scopes ?? Array.Empty<string>())
                    {
                        if (!string.IsNullOrWhiteSpace(scope) && !openIdConnect.Scope.Contains(scope))
                        {
                            openIdConnect.Scope.Add(scope);
                        }
                    }

                    // A failure on the way back from the provider (unreachable token endpoint, provider
                    // error) shows the same page as a failure on the way there.
                    openIdConnect.Events.OnRemoteFailure = context =>
                    {
                        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                            .CreateLogger(typeof(WebUIAuthenticationEndpoints))
                            .LogError(context.Failure, "Signing in to the Regulae Web UI failed on the way back from the OpenID Connect provider.");
                        context.Response.Redirect(WebUIAuthenticationDefaults.SignInUnavailablePath);
                        context.HandleResponse();
                        return Task.CompletedTask;
                    };

                    oidc.Configure?.Invoke(openIdConnect);
                });
        }
    }
}
