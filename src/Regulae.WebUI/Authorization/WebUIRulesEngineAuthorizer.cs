namespace Regulae.WebUI.Authorization
{
    using System;
    using System.Threading.Tasks;

    /// <summary>
    /// Maps rules engine operations to Web UI actions, so RQL checks the user's permissions before it
    /// reaches the rules engine.
    /// </summary>
    internal sealed class WebUIRulesEngineAuthorizer : IRulesEngineAuthorizer
    {
        private readonly Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync;

        public WebUIRulesEngineAuthorizer(Func<WebUIActions, string, ValueTask<bool>> isAllowedAsync)
        {
            this.isAllowedAsync = isAllowedAsync ?? throw new ArgumentNullException(nameof(isAllowedAsync));
        }

        public async ValueTask<bool> IsAuthorizedAsync(RulesEngineAuthorizationContext context)
        {
            var (operation, ruleset) = (context.Operation, context.Ruleset);
            if (operation == RulesEngineOperations.ReadUniqueConditions)
            {
                // Condition names are needed to read, search or match, so any of them allows it.
                return await this.isAllowedAsync(WebUIActions.RulesRead, ruleset).ConfigureAwait(false)
                    || await this.isAllowedAsync(WebUIActions.RulesSearch, ruleset).ConfigureAwait(false)
                    || await this.isAllowedAsync(WebUIActions.RulesMatch, ruleset).ConfigureAwait(false);
            }

            var action = ToAction(operation);
            return action != WebUIActions.None && await this.isAllowedAsync(action, ruleset).ConfigureAwait(false);
        }

        private static WebUIActions ToAction(RulesEngineOperations operation) => operation switch
        {
            RulesEngineOperations.ListRulesets => WebUIActions.RulesetsList,
            RulesEngineOperations.MatchRules => WebUIActions.RulesMatch,
            RulesEngineOperations.SearchRules => WebUIActions.RulesSearch,
            RulesEngineOperations.ReadRules => WebUIActions.RulesRead,
            RulesEngineOperations.AddRules => WebUIActions.RulesCreate,
            RulesEngineOperations.UpdateRules => WebUIActions.RulesUpdate,
            RulesEngineOperations.ActivateRules => WebUIActions.RulesActivate,
            RulesEngineOperations.CreateRuleset => WebUIActions.RulesetsCreate,
            _ => WebUIActions.None,
        };
    }
}
