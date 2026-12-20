namespace Regulae.WebUI.Services
{
    using System;
    using System.Threading.Tasks;
    using Regulae;
    using Regulae.Rql;
    using Regulae.WebUI.Authorization;

    /// <summary>
    /// A rules engine instance as seen by the current Web UI user: its engine checks every call
    /// against the user's permissions, and pages ask <see cref="IsAllowedAsync"/> before acting.
    /// </summary>
    internal sealed class AuthorizedRulesEngineInstance
    {
        private readonly Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync;

        public AuthorizedRulesEngineInstance(Guid id, string name, IRulesEngine rulesEngine, Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync)
        {
            this.Id = id;
            this.Name = name;
            this.RulesEngine = rulesEngine;
            this.isAllowedAsync = isAllowedAsync;
        }

        public Guid Id { get; }

        public string Name { get; }

        public IRulesEngine RulesEngine { get; }

        public IRqlEngine CreateRqlEngine()
        {
            var rqlOptions = RqlOptions.NewWithDefaults();
            rqlOptions.Authorizer = new WebUIRulesEngineAuthorizer(this.isAllowedAsync);
            return this.RulesEngine.GetRqlEngine(rqlOptions);
        }

        public ValueTask<bool> IsAllowedAsync(WebUIActions actions, string ruleset = null)
            => this.isAllowedAsync(actions, ruleset);
    }
}
