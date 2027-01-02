namespace Regulae.Management
{
    using System;
    using System.Collections.Generic;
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

        public async ValueTask<OperationResult> ReorderRulesAsync(string ruleset, IReadOnlyList<string> ruleNames)
        {
            var rulesets = await this.rulesSource.GetRulesetsAsync(new GetRulesetsArgs()).ConfigureAwait(false);
            if (!rulesets.ContainsKey(ruleset))
            {
                return Operation.Failure(OperationError.Create(
                    Constants.ErrorCodes.R0006,
                    $"The ruleset '{ruleset}' does not exist."));
            }

            var rules = await this.rulesSource.GetRulesFilteredAsync(new GetRulesFilteredArgs { Ruleset = ruleset }).ConfigureAwait(false);
            var missingRules = rules.ToDictionary(r => r.Name, StringComparer.Ordinal);
            var rulesBatchBuilder = new RulesBatchBuilder(ruleset);
            var errors = new List<OperationError>();
            var hasChanges = false;

            for (var i = 0; i < ruleNames.Count; i++)
            {
                if (!missingRules.Remove(ruleNames[i] ?? string.Empty, out var rule))
                {
                    errors.Add(CreateReorderError($"The rule '{ruleNames[i]}' is repeated or does not exist for ruleset '{ruleset}'."));
                    continue;
                }

                if (rule.Priority != i + 1)
                {
                    rulesBatchBuilder.ChangePriority(rule.Name, i + 1);
                    hasChanges = true;
                }
            }

            errors.AddRange(missingRules.Keys.Select(name => CreateReorderError(
                $"The rule '{name}' of ruleset '{ruleset}' is missing from the new order.")));

            if (errors.Count > 0)
            {
                return Operation.Failure(errors);
            }

            if (hasChanges)
            {
                await this.rulesSource.SaveRulesAsync(new SaveRulesArgs { Batch = rulesBatchBuilder.Build() }).ConfigureAwait(false);
            }

            return Operation.Success();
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

        private static OperationError CreateReorderError(string message) => OperationError.Create(Constants.ErrorCodes.R0029, message);
    }
}
