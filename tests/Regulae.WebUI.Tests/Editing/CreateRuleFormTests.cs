namespace Regulae.WebUI.Tests.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using System.Linq;
    using System.Security.Claims;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.ConditionNodes;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Editing;
    using Regulae.WebUI.Services;
    using Xunit;

    public class CreateRuleFormTests
    {
        private const string Discounts = "Discounts";
        private const string Empty = "Empty";

        [Fact]
        public async Task SaveAsync_AllFields_CreatesRule()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = " Summer ";
            form.Active = false;
            form.DateBegin = new DateTime(2027, 6, 1);
            form.HasNoDateEnd = false;
            form.DateEnd = new DateTime(2027, 9, 1);
            form.ContentType = ContentTypes.Decimal;
            form.Content = "0.15";
            AddValue(form, form.Conditions, "Country", Operators.In, "PT\nES");
            AddValue(form, form.Conditions, "Total", Operators.GreaterThan, "100.50");

            var isSaved = await form.SaveAsync();

            form.Errors.Should().BeEmpty();
            isSaved.Should().BeTrue();
            var rule = (await SearchAsync(rulesEngine, Empty)).Should().ContainSingle().Subject;
            rule.Name.Should().Be("Summer");
            rule.Active.Should().BeFalse();
            rule.DateBegin.Should().Be(new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc));
            rule.DateBegin.Kind.Should().Be(DateTimeKind.Utc);
            rule.DateEnd.Should().Be(new DateTime(2027, 9, 1, 0, 0, 0, DateTimeKind.Utc));
            rule.ContentContainer.GetContentAs<decimal>().Should().Be(0.15m);
            var group = rule.RootCondition.Should().BeOfType<ComposedConditionNode>().Subject;
            group.LogicalOperator.Should().Be(LogicalOperators.And);
            var values = group.ChildConditionNodes.Cast<ValueConditionNode>().ToArray();
            values[0].RightOperand.Value.Should().BeEquivalentTo(new[] { "PT", "ES" });
            values[1].RightOperand.Value.Should().Be(100.50m);
        }

        [Fact]
        public async Task SaveAsync_CreatedRule_MatchesItsConditions()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = "Summer";
            form.Content = "x";
            form.DateBegin = new DateTime(2020, 1, 1);
            AddValue(form, form.Conditions, "Country", Operators.In, "PT\nES");
            await form.SaveAsync();

            var matched = await rulesEngine.MatchOneAsync(Empty, new DateTime(2021, 1, 1), new Dictionary<string, object> { ["Country"] = "ES" });
            var notMatched = await rulesEngine.MatchOneAsync(Empty, new DateTime(2021, 1, 1), new Dictionary<string, object> { ["Country"] = "FR" });

            matched.Name.Should().Be("Summer");
            notMatched.Should().BeNull();
        }

        [Theory]
        [InlineData("Country", Operators.Equal, "PT", "PT")]
        [InlineData("Country", Operators.Equal, " P,T ", " P,T ")]
        [InlineData("Age", Operators.LesserThan, "-18", -18)]
        [InlineData("IsVip", Operators.NotEqual, "true", true)]
        public async Task SaveAsync_OneCondition_IsNotGrouped(string condition, Operators @operator, string value, object expected)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = "A";
            form.Content = "x";
            AddValue(form, form.Conditions, condition, @operator, value);

            (await form.SaveAsync()).Should().BeTrue();

            var node = (await SearchAsync(rulesEngine, Empty)).Single().RootCondition.Should().BeOfType<ValueConditionNode>().Subject;
            node.Operator.Should().Be(@operator);
            node.RightOperand.Value.Should().Be(expected);
        }

        [Fact]
        public async Task SaveAsync_NestedGroups_KeepsTree()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = "A";
            form.Content = "x";
            AddValue(form, form.Conditions, "Country", Operators.Equal, "PT");
            var group = form.Conditions.AddGroup();
            group.LogicalOperator = LogicalOperators.Or;
            AddValue(form, group, "Age", Operators.Equal, "1");
            AddValue(form, group, "IsVip", Operators.Equal, "true");

            (await form.SaveAsync()).Should().BeTrue();

            var root = (ComposedConditionNode)(await SearchAsync(rulesEngine, Empty)).Single().RootCondition;
            root.ChildConditionNodes.Should().HaveCount(2);
            root.ChildConditionNodes.Last().LogicalOperator.Should().Be(LogicalOperators.Or);
        }

        [Fact]
        public async Task SaveAsync_NoConditions_CreatesRuleWithoutThem()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = "A";
            form.Content = "x";

            (await form.SaveAsync()).Should().BeTrue();

            (await SearchAsync(rulesEngine, Empty)).Single().RootCondition.Should().BeNull();
        }

        [Fact]
        public async Task SaveAsync_NothingFilled_ShowsAllErrorsTogether()
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), ruleset: null);
            form.DateBegin = null;
            form.HasNoDateEnd = false;
            form.Conditions.AddValue();
            form.Conditions.AddGroup();

            (await form.SaveAsync()).Should().BeFalse();

            form.Errors.Should().Equal(
                "Choose a ruleset.",
                "Enter a name for the rule.",
                "Enter the date begin.",
                "Enter the date end, or select \"No end date\".",
                "Enter the content.",
                "Choose a condition on every row, or remove the row.",
                "A group needs at least two conditions.");
        }

        [Theory]
        [InlineData("Age", Operators.Equal, "1.5", "Condition 'Age': '1.5' is not a whole number.")]
        [InlineData("Total", Operators.Equal, "1,5", "Condition 'Total': '1,5' is not a number. Use a dot for decimals.")]
        [InlineData("Age", Operators.In, "1\nx", "Condition 'Age': 'x' is not a whole number.")]
        [InlineData("Country", Operators.Equal, "", "Condition 'Country': enter a value.")]
        [InlineData("Country", Operators.In, " \n ", "Condition 'Country': enter a value.")]
        public async Task SaveAsync_InvalidConditionValue_ShowsError(string condition, Operators @operator, string value, string error)
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Empty);
            form.Name = "A";
            form.Content = "x";
            AddValue(form, form.Conditions, condition, @operator, value);

            (await form.SaveAsync()).Should().BeFalse();

            form.Errors.Should().Equal(error);
        }

        [Theory]
        [InlineData(ContentTypes.Text, " a ", " a ")]
        [InlineData(ContentTypes.Integer, "-7", -7)]
        [InlineData(ContentTypes.Boolean, "true", true)]
        [InlineData(ContentTypes.Json, "5", 5)]
        public async Task SaveAsync_ContentType_SavesTypedContent(object type, string content, object expected)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = "A";
            form.ContentType = (ContentTypes)type;
            form.Content = content;

            (await form.SaveAsync()).Should().BeTrue();

            (await SearchAsync(rulesEngine, Empty)).Single().ContentContainer.GetContentAs<object>().Should().Be(expected);
        }

        [Theory]
        [InlineData(ContentTypes.Integer, "x")]
        [InlineData(ContentTypes.Integer, "99999999999")]
        [InlineData(ContentTypes.Decimal, "1,5")]
        [InlineData(ContentTypes.Json, "{")]
        [InlineData(ContentTypes.Json, "null")]
        public async Task SaveAsync_InvalidContent_ShowsOneError(object type, string content)
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Empty);
            form.Name = "A";
            form.ContentType = (ContentTypes)type;
            form.Content = content;

            (await form.SaveAsync()).Should().BeFalse();

            form.Errors.Should().ContainSingle();
        }

        [Fact]
        public async Task SaveAsync_JsonWithoutKnownClass_SavesExpandoObject()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Name = "A";
            form.ContentType = ContentTypes.Json;
            form.Content = """{ "Rate": 0.5, "Uses": 3, "Big": 5000000000, "Tags": ["a", null], "Inner": { "Ok": true } }""";

            (await form.SaveAsync()).Should().BeTrue();

            var content = (IDictionary<string, object>)(await SearchAsync(rulesEngine, Empty)).Single().ContentContainer.GetContentAs<ExpandoObject>();
            content["Rate"].Should().Be(0.5m);
            content["Uses"].Should().Be(3);
            content["Big"].Should().Be(5000000000L);
            content["Tags"].Should().BeEquivalentTo(new object[] { "a", null });
            ((IDictionary<string, object>)content["Inner"])["Ok"].Should().Be(true);
        }

        [Fact]
        public async Task SaveAsync_JsonWithClassOfOtherRules_SavesThatClass()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Discounts);
            form.Name = "C";
            form.Content = """{ "Rate": 0.5 }""";

            (await form.SaveAsync()).Should().BeTrue();

            form.ContentType.Should().Be(ContentTypes.Json, "the other rules have objects");
            form.ContentClass.Should().Be(typeof(Discount));
            (await SearchAsync(rulesEngine, Discounts)).Single(r => r.Name == "C").ContentContainer.GetContentAs<Discount>().Rate.Should().Be(0.5m);
        }

        [Fact]
        public async Task SelectRulesetAsync_OtherRulesHaveAnonymousType_UsesJsonWithoutClass()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var rule = Rule.Create("A").InRuleset(Empty).SetContent(new { Value = 1 }).Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Build().Rule;
            await rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtLargestNumber);

            var form = await CreateFormAsync(rulesEngine, Empty);

            form.ContentType.Should().Be(ContentTypes.Json);
            form.ContentClass.Should().BeNull();
        }

        [Fact]
        public async Task SaveAsync_JsonThatDoesNotFitClassOfOtherRules_ShowsError()
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Discounts);
            form.Name = "C";
            form.Content = """{ "Rat": 0.5 }""";

            (await form.SaveAsync()).Should().BeFalse();

            form.Errors.Should().ContainSingle().Which.Should().Contain("Discount");
        }

        [Theory]
        [InlineData(RulePlacements.First, null, "C,A,B")]
        [InlineData(RulePlacements.Last, null, "A,B,C")]
        [InlineData(RulePlacements.BeforeRule, "B", "A,C,B")]
        public async Task SaveAsync_Placement_SetsPriority(object placement, string beforeRule, string expected)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Discounts);
            form.Name = "C";
            form.Content = "{}";
            form.Placement = (RulePlacements)placement;
            form.BeforeRuleName = beforeRule;

            (await form.SaveAsync()).Should().BeTrue();

            string.Join(',', (await SearchAsync(rulesEngine, Discounts)).OrderBy(r => r.Priority).Select(r => r.Name)).Should().Be(expected);
        }

        [Theory]
        [InlineData(1, "C,A,B")]
        [InlineData(2, "A,C,B")]
        [InlineData(3, "A,B,C")]
        public async Task SaveAsync_PlacementAtNumber_SetsPriority(int number, string expected)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Discounts);
            form.Name = "C";
            form.Content = "{}";
            form.Placement = RulePlacements.AtNumber;
            form.PriorityNumber = number;

            (await form.SaveAsync()).Should().BeTrue();

            string.Join(',', (await SearchAsync(rulesEngine, Discounts)).OrderBy(r => r.Priority).Select(r => r.Name)).Should().Be(expected);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        public async Task SaveAsync_InvalidPriorityNumber_ShowsError(int? number)
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Empty);
            form.Name = "C";
            form.Content = "x";
            form.Placement = RulePlacements.AtNumber;
            form.PriorityNumber = number;

            (await form.SaveAsync()).Should().BeFalse();

            form.Errors.Should().Equal("Enter a priority number of 1 or more.");
        }

        [Fact]
        public async Task SaveAsync_NameAlreadyUsed_ShowsEngineErrorAndKeepsInput()
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Discounts);
            form.Name = "A";
            form.Content = "{}";

            (await form.SaveAsync()).Should().BeFalse();

            form.Errors.Should().ContainSingle().Which.Should().Contain("already exists");
            form.Name.Should().Be("A");
        }

        [Theory]
        [InlineData(PriorityCriterias.PrioritizeSmallestNumber, RulePlacements.Last)]
        [InlineData(PriorityCriterias.PrioritizeLargestNumber, RulePlacements.First)]
        public async Task LoadAsync_Placement_StartsWhereOtherRulesWin(PriorityCriterias criteria, object expected)
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Configure(o => o.UsePriorityCriteria(criteria)).Build();

            var form = await CreateRuleForm.LoadAsync(CreateInstance(rulesEngine, WebUIActions.All));

            form.Placement.Should().Be((RulePlacements)expected);
        }

        [Fact]
        public async Task SelectRulesetAsync_RulesNotReadable_HidesRuleNames()
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Discounts, WebUIActions.All & ~WebUIActions.RulesRead);

            form.RuleNames.Should().BeEmpty();
            form.ContentClass.Should().BeNull();
        }

        [Fact]
        public async Task LoadAsync_ListsConditionsByName()
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Empty);

            form.AvailableConditions.Select(c => c.Name).Should().Equal("Age", "Country", "IsVip", "Total");
        }

        [Fact]
        public async Task CreateConditionAsync_NewCondition_AddsItToTheGroup()
        {
            var rulesEngine = await CreateRulesEngineAsync();
            var form = await CreateFormAsync(rulesEngine, Empty);

            var error = await form.CreateConditionAsync(form.Conditions, " Channel ", DataTypes.String);

            error.Should().BeNull();
            form.AvailableConditions.Select(c => c.Name).Should().Equal("Age", "Channel", "Country", "IsVip", "Total");
            form.Conditions.Children.Should().ContainSingle().Which.Should().BeOfType<ConditionValueForm>().Which.Condition.Name.Should().Be("Channel");
            (await rulesEngine.GetConditionsAsync()).Should().ContainKey("Channel");
        }

        [Theory]
        [InlineData("Country")]
        [InlineData(" ")]
        public async Task CreateConditionAsync_InvalidName_ReturnsError(string name)
        {
            var form = await CreateFormAsync(await CreateRulesEngineAsync(), Empty);

            var error = await form.CreateConditionAsync(form.Conditions, name, DataTypes.String);

            error.Should().NotBeNullOrEmpty();
            form.Conditions.Children.Should().BeEmpty();
        }

        [Fact]
        public void SelectCondition_OtherDataType_ResetsOperatorAndValue()
        {
            var value = new ConditionGroupForm().AddValue();
            value.SelectCondition(new ConditionOption("Country", DataTypes.String));
            value.Operator = Operators.StartsWith;
            value.Value = "P";

            value.SelectCondition(new ConditionOption("City", DataTypes.String));
            var (keptOperator, keptValue) = (value.Operator, value.Value);
            value.SelectCondition(new ConditionOption("IsVip", DataTypes.Boolean));

            keptOperator.Should().Be(Operators.StartsWith);
            keptValue.Should().Be("P");
            value.Operator.Should().Be(Operators.Equal);
            value.Value.Should().Be("true");
            value.AllowedOperators.Should().Equal(Operators.Equal, Operators.NotEqual);
        }

        [Theory]
        [InlineData(DataTypes.String, "PT")]
        [InlineData(DataTypes.Integer, "1")]
        [InlineData(DataTypes.Decimal, "1")]
        [InlineData(DataTypes.Boolean, "true")]
        public async Task AllowedOperators_AllAreAcceptedByTheEngine(DataTypes dataType, string value)
        {
            var rulesEngine = await CreateRulesEngineAsync();
            await rulesEngine.CreateConditionAsync("Any", dataType);
            var form = await CreateFormAsync(rulesEngine, Empty);
            form.Content = "x";
            var condition = form.Conditions.AddValue();
            condition.SelectCondition(new ConditionOption("Any", dataType));
            condition.Value = value;

            foreach (var @operator in condition.AllowedOperators)
            {
                form.Name = @operator.ToString();
                condition.Operator = @operator;
                (await form.SaveAsync()).Should().BeTrue($"{@operator} is offered: {string.Join(' ', form.Errors)}");
            }
        }

        private static void AddValue(CreateRuleForm form, ConditionGroupForm group, string condition, Operators @operator, string value)
        {
            var row = group.AddValue();
            row.SelectCondition(form.AvailableConditions.Single(c => c.Name == condition));
            row.Operator = @operator;
            row.Value = value;
        }

        private static async Task<CreateRuleForm> CreateFormAsync(IRulesEngine rulesEngine, string ruleset, WebUIActions allowed = WebUIActions.All)
        {
            var form = await CreateRuleForm.LoadAsync(CreateInstance(rulesEngine, allowed));
            if (ruleset is not null)
            {
                await form.SelectRulesetAsync(ruleset);
            }

            return form;
        }

        private static AuthorizedRulesEngineInstance CreateInstance(IRulesEngine rulesEngine, WebUIActions allowed)
        {
            return new AuthorizedRulesEngineInstance(
                Guid.NewGuid(),
                "Sample",
                new AuthorizingRulesEngine(rulesEngine, "Sample", new ClaimsPrincipal(), IsAllowedAsync, logger: null, listeners: [], allowChanges: true),
                IsAllowedAsync);

            ValueTask<bool> IsAllowedAsync(WebUIActions actions, string ruleset) => new((allowed & actions) == actions);
        }

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            await rulesEngine.CreateRulesetAsync(Discounts);
            await rulesEngine.CreateRulesetAsync(Empty);
            await rulesEngine.CreateConditionAsync("Total", DataTypes.Decimal);
            await rulesEngine.CreateConditionAsync("Country", DataTypes.String);
            await rulesEngine.CreateConditionAsync("IsVip", DataTypes.Boolean);
            await rulesEngine.CreateConditionAsync("Age", DataTypes.Integer);
            foreach (var name in new[] { "A", "B" })
            {
                var rule = Rule.Create(name).InRuleset(Discounts).SetContent(new Discount { Rate = 1 }).Since(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Build().Rule;
                await rulesEngine.AddRuleAsync(rule, RuleAddPriorityOption.AtLargestNumber);
            }

            return rulesEngine;
        }

        private static async Task<Rule[]> SearchAsync(IRulesEngine rulesEngine, string ruleset)
            => (await rulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue))).ToArray();

        private sealed class Discount
        {
            public decimal Rate { get; set; }
        }
    }
}
