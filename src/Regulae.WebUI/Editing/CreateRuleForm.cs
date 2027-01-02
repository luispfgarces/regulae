namespace Regulae.WebUI.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Services;

    /// <summary>
    /// The data and behavior of the create rule modal. Dates are in UTC.
    /// </summary>
    internal sealed class CreateRuleForm
    {
        private readonly AuthorizedRulesEngineInstance instance;

        private CreateRuleForm(AuthorizedRulesEngineInstance instance)
        {
            this.instance = instance;

            // Starts where the new rule affects the other ones the least.
            this.Placement = instance.RulesEngine.Options.PriorityCriteria == PriorityCriterias.PrioritizeLargestNumber
                ? RulePlacements.First
                : RulePlacements.Last;
        }

        public bool Active { get; set; } = true;

        /// <summary>
        /// Gets the conditions of the instance, by name.
        /// </summary>
        public IReadOnlyList<ConditionOption> AvailableConditions { get; private set; } = [];

        public string BeforeRuleName { get; set; }

        public bool CanCreateConditions { get; private set; }

        public ConditionGroupForm Conditions { get; } = new ConditionGroupForm();

        public string Content { get; set; }

        /// <summary>
        /// Gets the class of the content of the other rules, which JSON is converted to, or <c>null</c> when it is not known.
        /// </summary>
        public Type ContentClass { get; private set; }

        public ContentTypes ContentType { get; set; } = ContentTypes.Text;

        public DateTime? DateBegin { get; set; } = DateTime.UtcNow.Date;

        public DateTime? DateEnd { get; set; }

        public IReadOnlyList<string> Errors { get; private set; } = [];

        public bool HasNoDateEnd { get; set; } = true;

        public string Name { get; set; }

        public RulePlacements Placement { get; set; }

        public int? PriorityNumber { get; set; } = 1;

        /// <summary>
        /// Gets the names of the rules of the ruleset by priority number. It is empty when the user can't read them.
        /// </summary>
        public IReadOnlyList<string> RuleNames { get; private set; } = [];

        public string Ruleset { get; private set; }

        public static ValueTask<bool> CanOpenAsync(AuthorizedRulesEngineInstance instance, string ruleset)
            => instance.IsAllowedAsync(WebUIActions.RulesCreate, ruleset);

        public static async Task<CreateRuleForm> LoadAsync(AuthorizedRulesEngineInstance instance)
        {
            var form = new CreateRuleForm(instance)
            {
                CanCreateConditions = await instance.IsAllowedAsync(WebUIActions.ConditionsCreate),
            };
            await form.LoadConditionsAsync();
            return form;
        }

        /// <summary>
        /// Creates a condition on the instance right away, and adds a row for it to the group.
        /// </summary>
        /// <returns>the error message, or <c>null</c> when it was created.</returns>
        public async Task<string> CreateConditionAsync(ConditionGroupForm group, string name, DataTypes dataType)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                return "Enter a name for the condition.";
            }

            try
            {
                var result = await this.instance.RulesEngine.CreateConditionAsync(name, dataType);
                if (!result.IsSuccess)
                {
                    return string.Join(' ', result.Errors.Select(e => e.Message));
                }

                await this.LoadConditionsAsync();
                group.AddValue().SelectCondition(new ConditionOption(name, dataType));
                return null;
            }
            catch (Exception exception)
            {
                // The rules engine wrapper has already logged it.
                return $"The condition could not be created: {exception.Message}";
            }
        }

        public async Task<bool> SaveAsync()
        {
            this.Name = this.Name?.Trim();
            var errors = new List<string>();
            this.ValidateFields(errors);
            var content = this.ReadContent(errors);
            var rootCondition = this.Conditions.ToRootConditionNode(errors);
            this.Errors = errors.Distinct(StringComparer.Ordinal).ToArray();
            if (errors.Count > 0)
            {
                return false;
            }

            try
            {
                var ruleResult = Rule.Create(this.Name)
                    .InRuleset(this.Ruleset)
                    .SetContent(content)
                    .Since(DateTime.SpecifyKind(this.DateBegin.Value, DateTimeKind.Utc))
                    .Until(this.HasNoDateEnd ? null : DateTime.SpecifyKind(this.DateEnd.Value, DateTimeKind.Utc))
                    .WithActive(this.Active)
                    .ApplyWhen(rootCondition)
                    .Build();
                if (!ruleResult.IsSuccess)
                {
                    this.Errors = ruleResult.Errors.Select(e => e.Message).ToArray();
                    return false;
                }

                var result = await this.instance.RulesEngine.AddRuleAsync(ruleResult.Rule, this.GetPriorityOption());
                this.Errors = result.Errors.Select(e => e.Message).ToArray();
                return result.IsSuccess;
            }
            catch (Exception exception)
            {
                // The rules engine wrapper has already logged it.
                this.Errors = [$"The rule could not be created: {exception.Message}"];
                return false;
            }
        }

        /// <summary>
        /// Chooses the ruleset, and follows the content of its rules when the user can read them.
        /// </summary>
        public async Task SelectRulesetAsync(string ruleset)
        {
            this.Ruleset = string.IsNullOrEmpty(ruleset) ? null : ruleset;
            IReadOnlyCollection<Rule> rules = [];
            if (this.Ruleset is not null && await this.instance.IsAllowedAsync(WebUIActions.RulesRead, this.Ruleset))
            {
                rules = await this.instance.RulesEngine.SearchAsync(new SearchArgs<string, string>(this.Ruleset, DateTime.MinValue, DateTime.MaxValue));
            }

            this.RuleNames = rules.OrderBy(r => r.Priority).Select(r => r.Name).ToArray();
            this.BeforeRuleName = this.RuleNames.FirstOrDefault();
            if (this.Placement == RulePlacements.BeforeRule && this.RuleNames.Count == 0)
            {
                this.Placement = RulePlacements.Last;
            }

            var contentClasses = rules.Select(r => r.ContentContainer.GetContentAs<object>()?.GetType()).Where(t => t is not null).Distinct().ToArray();
            var contentClass = contentClasses.Length == 1 ? contentClasses[0] : null;
            this.ContentClass = HasKnownClass(contentClass) ? contentClass : null;
            if (contentClass is not null && string.IsNullOrEmpty(this.Content))
            {
                this.ContentType = GetContentType(contentClass);
            }
        }

        private static ContentTypes GetContentType(Type type)
        {
            if (type == typeof(string))
            {
                return ContentTypes.Text;
            }

            if (type == typeof(int))
            {
                return ContentTypes.Integer;
            }

            if (type == typeof(decimal))
            {
                return ContentTypes.Decimal;
            }

            return type == typeof(bool) ? ContentTypes.Boolean : ContentTypes.Json;
        }

        private static bool HasKnownClass(Type type)
            => type is not null
                && type != typeof(ExpandoObject)
                && !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) // Anonymous types.
                && GetContentType(type) == ContentTypes.Json;

        private RuleAddPriorityOption GetPriorityOption() => this.Placement switch
        {
            RulePlacements.First => RuleAddPriorityOption.AtSmallestNumber,
            RulePlacements.BeforeRule => RuleAddPriorityOption.AtRuleName(this.BeforeRuleName),
            RulePlacements.AtNumber => RuleAddPriorityOption.AtNumber(this.PriorityNumber.Value),
            _ => RuleAddPriorityOption.AtLargestNumber,
        };

        private async Task LoadConditionsAsync()
        {
            var conditions = await this.instance.RulesEngine.GetConditionsAsync();
            this.AvailableConditions = conditions.Values
                .Select(c => new ConditionOption(c.Name, c.DataType))
                .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private object ReadContent(List<string> errors)
        {
            if (string.IsNullOrEmpty(this.Content))
            {
                errors.Add("Enter the content.");
                return null;
            }

            switch (this.ContentType)
            {
                case ContentTypes.Text:
                    return this.Content;

                case ContentTypes.Integer when ValueParser.TryParseInteger(this.Content, out var integer):
                    return integer;

                case ContentTypes.Integer:
                    errors.Add($"The content {ValueParser.NotIntegerMessage}");
                    return null;

                case ContentTypes.Decimal when ValueParser.TryParseDecimal(this.Content, out var number):
                    return number;

                case ContentTypes.Decimal:
                    errors.Add($"The content {ValueParser.NotDecimalMessage}");
                    return null;

                case ContentTypes.Boolean when bool.TryParse(this.Content, out var boolean):
                    return boolean;

                case ContentTypes.Boolean:
                    errors.Add("Choose true or false as the content.");
                    return null;

                default:
                    return this.ReadJsonContent(errors);
            }
        }

        private object ReadJsonContent(List<string> errors)
        {
            try
            {
                var content = JsonContentReader.Read(this.Content, this.ContentClass);
                if (content is null)
                {
                    errors.Add("The content can't be null.");
                }

                return content;
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException)
            {
                errors.Add(this.ContentClass is null
                    ? $"The content is not valid JSON: {exception.Message}"
                    : $"The content is not valid JSON for {this.ContentClass.Name}, which the other rules of the ruleset use: {exception.Message}");
                return null;
            }
        }

        private void ValidateFields(List<string> errors)
        {
            if (this.Ruleset is null)
            {
                errors.Add("Choose a ruleset.");
            }

            if (string.IsNullOrEmpty(this.Name))
            {
                errors.Add("Enter a name for the rule.");
            }

            if (this.Placement == RulePlacements.AtNumber && this.PriorityNumber is null or < 1)
            {
                errors.Add("Enter a priority number of 1 or more.");
            }

            if (this.DateBegin is null)
            {
                errors.Add("Enter the date begin.");
            }

            if (!this.HasNoDateEnd && this.DateEnd is null)
            {
                errors.Add("Enter the date end, or select \"No end date\".");
            }
        }
    }
}
