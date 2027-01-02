namespace Regulae.WebUI.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Security.Claims;
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.Components.Authorization;
    using Microsoft.Extensions.Logging;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Changes;

    /// <summary>
    /// The current user's view of the Web UI, scoped to a Blazor circuit. Resolves the user once,
    /// caches their permissions for the circuit, and hands out authorized instances.
    /// </summary>
    internal sealed class WebUIAuthorizationContext
    {
        private static readonly ClaimsPrincipal anonymousUser = new ClaimsPrincipal(new ClaimsIdentity());
        private readonly bool allowChanges;
        private readonly AuthenticationStateProvider authenticationStateProvider;
        private readonly IEnumerable<IWebUIChangeListener> changeListeners;
        private readonly IRulesEngineInstanceProvider instanceProvider;
        private readonly ILogger logger;
        private readonly ConcurrentDictionary<(string Instance, string Ruleset), WebUIActions> permissionsCache;
        private readonly IWebUIPermissionProvider permissionProvider;
        private ClaimsPrincipal user;

        public WebUIAuthorizationContext(
            IWebUIPermissionProvider permissionProvider,
            IRulesEngineInstanceProvider instanceProvider,
            ILoggerFactory loggerFactory,
            WebUIOptions options,
            IEnumerable<IWebUIChangeListener> changeListeners,
            AuthenticationStateProvider authenticationStateProvider = null)
        {
            this.permissionProvider = permissionProvider;
            this.instanceProvider = instanceProvider;
            this.allowChanges = options.AllowChanges;
            this.changeListeners = changeListeners;
            this.authenticationStateProvider = authenticationStateProvider;
            this.logger = loggerFactory?.CreateLogger("Regulae.WebUI.Authorization");
            this.permissionsCache = new ConcurrentDictionary<(string, string), WebUIActions>();
        }

        public async Task<AuthorizedRulesEngineInstance> GetInstanceAsync(Guid instanceId)
        {
            var instance = this.instanceProvider.GetInstance(instanceId);
            if (instance is null || !await this.IsAllowedAsync(WebUIActions.InstanceView, instance.Name).ConfigureAwait(false))
            {
                return null;
            }

            return await this.CreateAuthorizedInstanceAsync(instance).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<AuthorizedRulesEngineInstance>> GetInstancesAsync()
        {
            var instances = new List<AuthorizedRulesEngineInstance>();
            foreach (var instance in this.instanceProvider.GetAllInstances())
            {
                if (await this.IsAllowedAsync(WebUIActions.InstanceView, instance.Name).ConfigureAwait(false))
                {
                    instances.Add(await this.CreateAuthorizedInstanceAsync(instance).ConfigureAwait(false));
                }
            }

            return instances;
        }

        public async Task<ClaimsPrincipal> GetUserAsync()
        {
            if (this.user is null)
            {
                var state = this.authenticationStateProvider is null
                    ? null
                    : await this.authenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false);
                this.user = state?.User ?? anonymousUser;
            }

            return this.user;
        }

        public async ValueTask<bool> IsAllowedAsync(WebUIActions actions, string instance, string ruleset = null)
        {
            if (actions == WebUIActions.None)
            {
                return false;
            }

            var key = (instance, ruleset);
            if (!this.permissionsCache.TryGetValue(key, out var allowed))
            {
                var currentUser = await this.GetUserAsync().ConfigureAwait(false);
                allowed = await this.permissionProvider.GetAllowedActionsAsync(new WebUIPermissionContext(currentUser, instance, ruleset)).ConfigureAwait(false);
                if (!this.allowChanges)
                {
                    allowed &= ~AuthorizingRulesEngine.ChangeActions;
                }

                this.permissionsCache[key] = allowed;
            }

            var isAllowed = (allowed & actions) == actions;
            if (!isAllowed)
            {
                // Debug only: denials also come from routine filtering (hidden rulesets).
                this.logger?.LogDebug(
                    "Regulae Web UI denied {Actions} to user '{User}' on instance '{Instance}', ruleset '{Ruleset}'.",
                    actions,
                    this.user?.Identity?.Name ?? "(anonymous)",
                    instance,
                    ruleset);
            }

            return isAllowed;
        }

        private async Task<AuthorizedRulesEngineInstance> CreateAuthorizedInstanceAsync(RulesEngineInstance instance)
        {
            var currentUser = await this.GetUserAsync().ConfigureAwait(false);
            ValueTask<bool> IsAllowedOnInstanceAsync(WebUIActions actions, string ruleset) => this.IsAllowedAsync(actions, instance.Name, ruleset);
            var rulesEngine = new AuthorizingRulesEngine(
                instance.RulesEngine,
                instance.Name,
                currentUser,
                IsAllowedOnInstanceAsync,
                this.logger,
                this.changeListeners,
                this.allowChanges);
            return new AuthorizedRulesEngineInstance(instance.Id, instance.Name, rulesEngine, IsAllowedOnInstanceAsync);
        }
    }
}
