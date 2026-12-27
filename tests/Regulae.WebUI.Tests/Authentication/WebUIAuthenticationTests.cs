namespace Regulae.WebUI.Tests.Authentication
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Security.Claims;
    using System.Text.Encodings.Web;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.AspNetCore.TestHost;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;
    using Microsoft.IdentityModel.Protocols.OpenIdConnect;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Authentication;
    using Xunit;

    public class WebUIAuthenticationTests
    {
        private const string FakeAuthorizationEndpoint = "https://login.example.com/authorize";
        private const string TestSignInPath = "/test/sign-in";

        [Theory]
        [InlineData("/regulae-ui/instance")]
        [InlineData("/regulae-ui")]
        public async Task OpenIdConnect_GivenAnonymousVisitor_RedirectsToLoginWithReturnUrl(string path)
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseOpenIdConnect(ConfigureFakeProvider));
            using var client = CreateClient(host);

            // Act
            var response = await client.GetAsync(path);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            var location = response.Headers.Location!.ToString();
            location.Should().Contain(WebUIAuthenticationDefaults.LoginPath);
            location.Should().Contain("returnUrl=" + Uri.EscapeDataString(path));
        }

        [Fact]
        public async Task OpenIdConnect_GivenUnreachableProvider_LoginShowsSignInUnavailable()
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseOpenIdConnect(ConfigureUnreachableProvider));
            using var client = CreateClient(host);

            // Act
            var login = await client.GetAsync(WebUIAuthenticationDefaults.LoginPath + "?returnUrl=%2Fregulae-ui");
            var page = await client.GetAsync(WebUIAuthenticationDefaults.SignInUnavailablePath);
            var pageBody = await page.Content.ReadAsStringAsync();

            // Assert
            login.StatusCode.Should().Be(HttpStatusCode.Redirect);
            login.Headers.Location!.ToString().Should().Be(WebUIAuthenticationDefaults.SignInUnavailablePath);
            page.StatusCode.Should().Be(HttpStatusCode.OK);
            page.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
            pageBody.Should().Contain("Sign-in is temporarily unavailable").And.Contain("href=\"/regulae-ui\"");
        }

        [Fact]
        public async Task OpenIdConnect_GivenUnreachableProvider_LogoutStillSignsOutLocally()
        {
            // Arrange
            using var host = await StartHostAsync(o =>
            {
                o.AllowAnonymous = true;
                o.UseOpenIdConnect(ConfigureUnreachableProvider);
            });
            using var client = CreateClient(host);
            using var logoutRequest = await CreateSignedInLogoutRequestAsync(client);

            // Act
            var response = await client.SendAsync(logoutRequest);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.ToString().Should().Be("/regulae-ui");
            response.Headers.GetValues("Set-Cookie").Should().Contain(c => c.StartsWith(".Regulae.WebUI=;", StringComparison.Ordinal), "the Web UI cookie must be cleared");
        }

        [Fact]
        public async Task OpenIdConnect_GivenAnonymousVisitor_ProtectsTheBlazorHub()
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseOpenIdConnect(ConfigureFakeProvider));
            using var client = CreateClient(host);

            // Act
            var response = await client.PostAsync("/_blazor/negotiate?negotiateVersion=1", content: null);

            // Assert
            response.StatusCode.Should().BeOneOf([HttpStatusCode.Redirect, HttpStatusCode.Unauthorized], "the circuit must not start without a signed-in user");
        }

        [Fact]
        public async Task OpenIdConnect_GivenAllowAnonymous_ServesPages()
        {
            // Arrange
            using var host = await StartHostAsync(o =>
            {
                o.AllowAnonymous = true;
                o.UseOpenIdConnect(ConfigureFakeProvider);
            });
            using var client = CreateClient(host);

            // Act
            var response = await client.GetAsync("/regulae-ui/instance");
            var body = await response.Content.ReadAsStringAsync();

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            body.Should().Contain("Sign in");
        }

        [Fact]
        public async Task OpenIdConnect_LoginEndpoint_ChallengesWithLocalReturnUrlOnly()
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseOpenIdConnect(ConfigureFakeProvider));
            using var client = CreateClient(host);

            // Act
            var response = await client.GetAsync("/regulae-ui/account/login?returnUrl=https%3A%2F%2Fevil.example.com");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.ToString().Should().StartWith(FakeAuthorizationEndpoint);
        }

        [Fact]
        public async Task OpenIdConnect_LogoutWithoutAntiforgeryToken_IsRejected()
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseOpenIdConnect(ConfigureFakeProvider));
            using var client = CreateClient(host);

            // Act
            var response = await client.PostAsync("/regulae-ui/account/logout", new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)));

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task OpenIdConnect_LogoutWithSignedInUsersToken_SignsOutAtProvider()
        {
            // Arrange
            using var host = await StartHostAsync(o =>
            {
                o.AllowAnonymous = true;
                o.UseOpenIdConnect(ConfigureFakeProvider);
            });
            using var client = CreateClient(host);
            using var logoutRequest = await CreateSignedInLogoutRequestAsync(client);

            // Act
            var response = await client.SendAsync(logoutRequest);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.ToString().Should().StartWith("https://login.example.com/logout");
        }

        [Fact]
        public async Task Host_GivenHostScheme_UsesHostSignIn()
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseHostAuthentication(TestAuthHandler.SchemeName), addHostScheme: true);
            using var anonymous = CreateClient(host);
            using var signedIn = CreateClient(host);
            signedIn.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "carol");

            // Act
            var anonymousResponse = await anonymous.GetAsync("/regulae-ui/instance");
            var signedInResponse = await signedIn.GetAsync("/regulae-ui/instance");
            var body = await signedInResponse.Content.ReadAsStringAsync();

            // Assert
            anonymousResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            signedInResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            body.Should().Contain("carol");
        }

        [Fact]
        public async Task None_ServesPagesToEveryone()
        {
            // Arrange
            using var host = await StartHostAsync(configure: null);
            using var client = CreateClient(host);

            // Act
            var response = await client.GetAsync("/regulae-ui/instance");
            var body = await response.Content.ReadAsStringAsync();

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            body.Should().NotContain("Sign in");
        }

        [Theory]
        [InlineData(null, "/regulae-ui")]
        [InlineData("", "/regulae-ui")]
        [InlineData("/regulae-ui/rulesets", "/regulae-ui/rulesets")]
        [InlineData("https://evil.example.com", "/regulae-ui")]
        [InlineData("//evil.example.com", "/regulae-ui")]
        [InlineData("/\\evil.example.com", "/regulae-ui")]
        [InlineData("regulae-ui", "/regulae-ui")]
        public void ToLocalPath_GivenReturnUrl_KeepsOnlyLocalPaths(string returnUrl, string expected)
        {
            // Act
            var actual = WebUIAuthenticationEndpoints.ToLocalPath(returnUrl!);

            // Assert
            actual.Should().Be(expected);
        }

        [Fact]
        public void Validate_GivenOpenIdConnectWithoutAuthorityAndClientId_ThrowsWithEveryProblem()
        {
            // Arrange
            var options = new WebUIAuthenticationOptions { Mode = WebUIAuthenticationModes.OpenIdConnect };

            // Act
            var act = () => WebUIAuthenticationRegistration.Validate(options);

            // Assert
            act.Should().Throw<InvalidOperationException>()
                .Which.Message.Should().ContainAll("Authority must be an absolute URL", "ClientId is required");
        }

        private static void ConfigureFakeProvider(WebUIOpenIdConnectOptions oidc)
        {
            oidc.Authority = "https://login.example.com";
            oidc.ClientId = "regulae-ui";
            oidc.Configure = o => o.Configuration = new OpenIdConnectConfiguration
            {
                AuthorizationEndpoint = FakeAuthorizationEndpoint,
                EndSessionEndpoint = "https://login.example.com/logout",
                Issuer = "https://login.example.com",
            };
        }

        private static async Task<HttpRequestMessage> CreateSignedInLogoutRequestAsync(HttpClient client)
        {
            var signIn = await client.GetAsync(TestSignInPath);
            var sessionCookie = GetCookie(signIn, ".Regulae.WebUI");
            using var pageRequest = new HttpRequestMessage(HttpMethod.Get, "/regulae-ui/instance");
            pageRequest.Headers.Add("Cookie", sessionCookie);
            var page = await client.SendAsync(pageRequest);
            var pageBody = await page.Content.ReadAsStringAsync();
            var token = Regex.Match(pageBody, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.None, TimeSpan.FromSeconds(1)).Groups[1].Value;
            var antiforgeryCookie = GetCookie(page, ".AspNetCore.Antiforgery.");

            var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/regulae-ui/account/logout")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal) { { "__RequestVerificationToken", token } }),
            };
            logoutRequest.Headers.Add("Cookie", $"{sessionCookie}; {antiforgeryCookie}");
            pageBody.Should().Contain("Sign out");
            token.Should().NotBeEmpty();
            return logoutRequest;
        }

        private static void ConfigureUnreachableProvider(WebUIOpenIdConnectOptions oidc)
        {
            // Nothing listens on port 9 (discard), so loading the provider's configuration fails.
            oidc.Authority = "http://127.0.0.1:9/realms/rules";
            oidc.ClientId = "regulae-ui";
            oidc.RequireHttpsMetadata = false;
        }

        private static string GetCookie(HttpResponseMessage response, string namePrefix)
        {
            response.Headers.TryGetValues("Set-Cookie", out var cookies).Should().BeTrue();
            return cookies!.First(c => c.StartsWith(namePrefix, StringComparison.Ordinal)).Split(';')[0];
        }

        private static HttpClient CreateClient(IHost host)
        {
            var server = host.GetTestServer();
            server.PreserveExecutionContext = true;
            var client = server.CreateClient();
            return client;
        }

        private static async Task<IHost> StartHostAsync(Action<WebUIAuthenticationOptions> configure, bool addHostScheme = false)
        {
            var host = new HostBuilder()
                .ConfigureWebHost(web => web
                    .UseTestServer()
                    .ConfigureServices(services =>
                    {
                        services.AddLogging(l => l.SetMinimumLevel(LogLevel.Warning));
                        var mvc = services.AddControllersWithViews()
                            .AddRegulaeWebUI(registrar => registrar.AddInstance("Test", (_, _) => RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build()));
                        if (configure is not null)
                        {
                            mvc.AddRegulaeWebUIAuthentication(configure);
                        }

                        if (addHostScheme)
                        {
                            services.AddAuthentication(TestAuthHandler.SchemeName)
                                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
                        }
                    })
                    .Configure(app =>
                    {
                        // Signs in to the Web UI cookie directly, standing in for a completed provider sign-in.
                        app.Map(TestSignInPath, signIn => signIn.Run(context => context.SignInAsync(
                            WebUIAuthenticationDefaults.CookieScheme,
                            new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "Alice")], WebUIAuthenticationDefaults.CookieScheme, "name", "roles")))));
                        app.UseRouting();
                        app.UseAuthentication();
                        app.UseAuthorization();
                        app.UseAntiforgery();
                        app.UseRegulaeWebUI();
                    }))
                .Build();
            await host.StartAsync();
            return host;
        }

        private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
        {
            public const string SchemeName = "Test";
            public const string UserHeader = "X-Test-User";

            public TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
                : base(options, logger, encoder)
            {
            }

            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                if (!this.Request.Headers.TryGetValue(UserHeader, out var user))
                {
                    return Task.FromResult(AuthenticateResult.NoResult());
                }

                var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, user.ToString())], SchemeName);
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
            }
        }
    }
}
