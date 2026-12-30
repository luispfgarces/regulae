namespace Regulae.Management
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentValidation;
    using Regulae.Source;
    using Regulae.Validation;

    internal class UpdateRuleController : IUpdateRuleController
    {
        private readonly IRulesSource rulesSource;
        private readonly IValidatorProvider validatorProvider;

        public UpdateRuleController(IRulesSource rulesSource, IValidatorProvider validatorProvider)
        {
            this.rulesSource = rulesSource ?? throw new ArgumentNullException(nameof(rulesSource));
            this.validatorProvider = validatorProvider ?? throw new ArgumentNullException(nameof(validatorProvider));
        }

        public async ValueTask<OperationResult> UpdateRuleAsync(Rule rule)
        {
            await ManagementOperations.Manage(rule.Ruleset)
                .UsingSource(this.rulesSource)
                .FilterPrioritiesRangeUsingUpdatedRule(rule)
                .ReOrganizePrioritiesUsingUpdatedRule(rule)
                .SetRuleForUpdate(rule)
                .ExecuteOperationsAsync()
                .ConfigureAwait(false);

            return Operation.Success();
        }

        public async ValueTask<OperationResult> ValidateUpdateRuleAsync(Rule rule)
        {
            // Changes are validated against the stored rule, as only some properties can be updated.
            var getRulesFilteredArgs = new GetRulesFilteredArgs
            {
                Name = rule.Name,
                Ruleset = rule.Ruleset,
            };
            var existentRules = await this.rulesSource.GetRulesFilteredAsync(getRulesFilteredArgs).ConfigureAwait(false);
            var existentRule = existentRules.FirstOrDefault(r => string.Equals(r.Name, rule.Name, StringComparison.Ordinal));
            if (existentRule is null)
            {
                return Operation.Failure(OperationError.Create(
                    Constants.ErrorCodes.R0008,
                    $"A rule with name '{rule.Name}' does not exist for ruleset '{rule.Ruleset}'."));
            }

            var ruleValidator = this.validatorProvider.GetValidatorFor<Rule>();
            var validationContext = new ValidationContext<Rule>(existentRule.WithUpdatesFrom(rule));
            var validationResult = await ruleValidator.ValidateAsync(validationContext).ConfigureAwait(false);

            if (!validationResult.IsValid)
            {
                return Operation.Failure([.. validationResult.Errors.Select(ve => OperationError.Create(ve.ErrorCode, ve.ErrorMessage))]);
            }

            return Operation.Success();
        }
    }
}
