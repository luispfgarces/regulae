namespace Regulae.WebUI
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Services;

    /// <summary>
    /// Extensions for registering Web UI under the <see cref="IMvcBuilder"/>.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public static class WebUIMvcBuilderExtensions
    {
        /// <summary>
        /// Adds the Regulae web UI to the application, registering the rules engine instances
        /// available to the web UI.
        /// </summary>
        /// <param name="mvcBuilder">The MVC builder.</param>
        /// <param name="instancesRegistrationAction">The instances registration action.</param>
        /// <returns></returns>
        public static IMvcBuilder AddRegulaeWebUI(this IMvcBuilder mvcBuilder, Action<IRulesEngineInstancesRegistrar> instancesRegistrationAction)
        {
            mvcBuilder.Services.AddRegulaeWebUIServices(instancesRegistrationAction);

            return mvcBuilder
                .AddApplicationPart(typeof(WebUIMvcBuilderExtensions).Assembly);
        }

        /// <summary>
        /// Adds the Regulae web UI to the application, registering the rules engine instances
        /// available to the web UI.
        /// </summary>
        /// <param name="mvcCoreBuilder">The MVC core builder.</param>
        /// <param name="instancesRegistrationAction">The instances registration action.</param>
        /// <returns></returns>
        public static IMvcCoreBuilder AddRegulaeWebUI(this IMvcCoreBuilder mvcCoreBuilder, Action<IRulesEngineInstancesRegistrar> instancesRegistrationAction)
        {
            mvcCoreBuilder.Services.AddRegulaeWebUIServices(instancesRegistrationAction);

            return mvcCoreBuilder
                .AddApplicationPart(typeof(WebUIMvcBuilderExtensions).Assembly);
        }

        /// <summary>
        /// Restricts what each user can do on the Regulae Web UI with permission grants. Without
        /// it, every visitor can do everything (the default).
        /// </summary>
        /// <param name="mvcBuilder">The MVC builder.</param>
        /// <param name="authorizationOptionsAction">The authorization options configuration action.</param>
        /// <returns></returns>
        public static IMvcBuilder AddRegulaeWebUIAuthorization(this IMvcBuilder mvcBuilder, Action<WebUIAuthorizationOptions> authorizationOptionsAction)
        {
            ArgumentNullException.ThrowIfNull(mvcBuilder);
            mvcBuilder.Services.AddRegulaeWebUIAuthorizationServices(authorizationOptionsAction);
            return mvcBuilder;
        }

        /// <summary>
        /// Restricts what each user can do on the Regulae Web UI with permission grants bound from
        /// configuration (a section with a <c>Grants</c> list).
        /// </summary>
        /// <param name="mvcBuilder">The MVC builder.</param>
        /// <param name="authorizationConfiguration">The configuration section holding the grants.</param>
        /// <returns></returns>
        public static IMvcBuilder AddRegulaeWebUIAuthorization(this IMvcBuilder mvcBuilder, IConfiguration authorizationConfiguration)
        {
            ArgumentNullException.ThrowIfNull(authorizationConfiguration);
            return mvcBuilder.AddRegulaeWebUIAuthorization(options => authorizationConfiguration.Bind(options));
        }

        /// <summary>
        /// Restricts what each user can do on the Regulae Web UI with permission grants. Without
        /// it, every visitor can do everything (the default).
        /// </summary>
        /// <param name="mvcCoreBuilder">The MVC core builder.</param>
        /// <param name="authorizationOptionsAction">The authorization options configuration action.</param>
        /// <returns></returns>
        public static IMvcCoreBuilder AddRegulaeWebUIAuthorization(this IMvcCoreBuilder mvcCoreBuilder, Action<WebUIAuthorizationOptions> authorizationOptionsAction)
        {
            ArgumentNullException.ThrowIfNull(mvcCoreBuilder);
            mvcCoreBuilder.Services.AddRegulaeWebUIAuthorizationServices(authorizationOptionsAction);
            return mvcCoreBuilder;
        }

        /// <summary>
        /// Restricts what each user can do on the Regulae Web UI with permission grants bound from
        /// configuration (a section with a <c>Grants</c> list).
        /// </summary>
        /// <param name="mvcCoreBuilder">The MVC core builder.</param>
        /// <param name="authorizationConfiguration">The configuration section holding the grants.</param>
        /// <returns></returns>
        public static IMvcCoreBuilder AddRegulaeWebUIAuthorization(this IMvcCoreBuilder mvcCoreBuilder, IConfiguration authorizationConfiguration)
        {
            ArgumentNullException.ThrowIfNull(authorizationConfiguration);
            return mvcCoreBuilder.AddRegulaeWebUIAuthorization(options => authorizationConfiguration.Bind(options));
        }

        private static void AddRegulaeWebUIAuthorizationServices(this IServiceCollection services, Action<WebUIAuthorizationOptions> authorizationOptionsAction)
        {
            ArgumentNullException.ThrowIfNull(authorizationOptionsAction);

            var options = new WebUIAuthorizationOptions();
            authorizationOptionsAction(options);

            // Validates the grants now, so a bad configuration fails at startup.
            var permissionProvider = new GrantsPermissionProvider(options);
            services.RemoveAll<IWebUIPermissionProvider>();
            services.AddSingleton<IWebUIPermissionProvider>(permissionProvider);
        }

        private static void AddRegulaeWebUIServices(this IServiceCollection services, Action<IRulesEngineInstancesRegistrar> instancesRegistrationAction)
        {
            var rulesEngineInstanceProvider = new RulesEngineInstanceProvider();
            instancesRegistrationAction(rulesEngineInstanceProvider);
            services.AddSingleton(rulesEngineInstanceProvider);
            services.AddSingleton<IRulesEngineInstanceProvider>(rulesEngineInstanceProvider);
            services.AddSingleton<WebUIOptionsRegistry>();
            services.AddTransient(sp => sp.GetRequiredService<WebUIOptionsRegistry>().RegisteredOptions);

            // Authorization: open to everyone unless grants or a custom provider are registered.
            services.TryAddSingleton<IWebUIPermissionProvider>(AllowAllPermissionProvider.Instance);
            services.AddScoped<WebUIAuthorizationContext>();

            // Blazor
            services.AddRazorComponents()
                .AddInteractiveServerComponents();
            services.AddBlazorBootstrap();
        }
    }
}