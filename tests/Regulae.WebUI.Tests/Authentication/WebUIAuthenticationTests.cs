namespace Regulae.WebUI.Tests.Authentication
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Security.Claims;
    using System.Text.Encodings.Web;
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

        [Theory]
        [InlineData("/regulae-ui/instance")]
        [InlineData("/regulae-ui")]
        public async Task OpenIdConnect_GivenAnonymousVisitor_RedirectsToProvider(string path)
        {
            // Arrange
            using var host = await StartHostAsync(o => o.UseOpenIdConnect(ConfigureFakeProvider));
            using var client = CreateClient(host);

            // Act
            var response = await client.GetAsync(path);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.ToString().Should().StartWith(FakeAuthorizationEndpoint);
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
            response.StatusCode.Should().Be(HttpStatusCode.Redirect, "the circuit must not start without a signed-in user");
            response.Headers.Location!.ToString().Should().StartWith(FakeAuthorizationEndpoint);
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
