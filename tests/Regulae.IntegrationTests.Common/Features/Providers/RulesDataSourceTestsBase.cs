namespace Regulae.IntegrationTests.Common.Features.Providers
{
    using System.Collections;
    using System.Globalization;
    using FluentAssertions;
    using Regulae;
    using Regulae.Builder;
    using Regulae.ConditionNodes;
    using Xunit;

    /// <summary>
    /// The behavior every <see cref="IRulesDataSource"/> must have. Each provider runs these tests
    /// by inheriting this class and giving an empty data source to each test.
    /// </summary>
    public abstract class RulesDataSourceTestsBase
    {
        private const string OtherRuleset = "Returns";
        private const string Ruleset = "Sales";

        private static readonly DateTime DefaultDateBegin = Date("2020-01-01T00:00:00Z");

        public enum Color
        {
            Red = 1,
            Green = 2,
        }

        public static IEnumerable<object[]> Operands => new[]
        {
            new object[] { Operators.Equal, 42, DataTypes.Integer, Cardinalities.One },
            new object[] { Operators.Equal, -7, DataTypes.Integer, Cardinalities.One },
            new object[] { Operators.GreaterThan, 99.90m, DataTypes.Decimal, Cardinalities.One },
            new object[] { Operators.GreaterThan, 0.1234567890123456789012345678m, DataTypes.Decimal, Cardinalities.One },
            new object[] { Operators.Equal, "São Tomé \"quoted\" 日本", DataTypes.String, Cardinalities.One },
            new object[] { Operators.Equal, string.Empty, DataTypes.String, Cardinalities.One },
            new object[] { Operators.Equal, true, DataTypes.Boolean, Cardinalities.One },
            new object[] { Operators.Equal, false, DataTypes.Boolean, Cardinalities.One },
            new object[] { Operators.In, new[] { 1, 2, 3 }, DataTypes.Integer, Cardinalities.Many },
            new object[] { Operators.In, new[] { 1.5m, 2.25m }, DataTypes.Decimal, Cardinalities.Many },
            new object[] { Operators.In, new[] { "PT", "ES" }, DataTypes.String, Cardinalities.Many },
            new object[] { Operators.In, new[] { true, false }, DataTypes.Boolean, Cardinalities.Many },
        };

        public static IEnumerable<object[]> OperatorsWithOperand => new[]
        {
            new object[] { Operators.Equal, "PT" },
            new object[] { Operators.NotEqual, "PT" },
            new object[] { Operators.GreaterThan, 1 },
            new object[] { Operators.GreaterThanOrEqual, 1 },
            new object[] { Operators.LesserThan, 1 },
            new object[] { Operators.LesserThanOrEqual, 1 },
            new object[] { Operators.Contains, "PT" },
            new object[] { Operators.NotContains, "PT" },
            new object[] { Operators.In, new[] { "PT", "ES" } },
            new object[] { Operators.NotIn, new[] { "PT", "ES" } },
            new object[] { Operators.StartsWith, "PT" },
            new object[] { Operators.EndsWith, "PT" },
            new object[] { Operators.CaseInsensitiveStartsWith, "PT" },
            new object[] { Operators.CaseInsensitiveEndsWith, "PT" },
            new object[] { Operators.NotStartsWith, "PT" },
            new object[] { Operators.NotEndsWith, "PT" },
        };

        [Theory]
        [InlineData(DataTypes.Integer)]
        [InlineData(DataTypes.Decimal)]
        [InlineData(DataTypes.String)]
        [InlineData(DataTypes.Boolean)]
        public async Task CreateConditionAsync_NewCondition_IsReturnedWithItsDataType(DataTypes dataType)
        {
            var dataSource = await this.CreateDataSourceAsync();

            await dataSource.CreateConditionAsync("Country", dataType);

            var condition = (await dataSource.GetConditionsAsync()).Should().ContainSingle().Subject;
            condition.Key.Should().Be("Country");
            condition.Value.Name.Should().Be("Country");
            condition.Value.DataType.Should().Be(dataType);
            condition.Value.Creation.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        }

        [Fact]
        public async Task CreateRulesetAsync_NamesThatDifferOnlyInCasing_AreDifferentRulesets()
        {
            var dataSource = await this.CreateDataSourceAsync();

            await dataSource.CreateRulesetAsync("Sales");
            await dataSource.CreateRulesetAsync("SALES");

            var rulesets = await dataSource.GetRulesetsAsync();
            rulesets.Keys.Should().BeEquivalentTo("Sales", "SALES");
            rulesets["Sales"].Name.Should().Be("Sales");
            rulesets["Sales"].Creation.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        }

        [Theory]
        [InlineData("2020-01-01T00:00:00Z", "2020-01-09T23:59:59Z", false)] // Ends before the rule begins.
        [InlineData("2020-01-01T00:00:00Z", "2020-01-10T00:00:00Z", true)] // The begin date is inclusive.
        [InlineData("2020-01-12T00:00:00Z", "2020-01-13T00:00:00Z", true)]
        [InlineData("2020-01-01T00:00:00Z", "2020-02-01T00:00:00Z", true)]
        [InlineData("2020-01-19T23:59:59Z", "2020-02-01T00:00:00Z", true)]
        [InlineData("2020-01-20T00:00:00Z", "2020-02-01T00:00:00Z", false)] // The end date is exclusive.
        public async Task GetRulesAsync_RuleWithDateEnd_IsReturnedWhenDatesOverlap(string dateBegin, string dateEnd, bool isReturned)
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1, dateBegin: Date("2020-01-10T00:00:00Z"), dateEnd: Date("2020-01-20T00:00:00Z")));

            var rules = await dataSource.GetRulesAsync(Ruleset, Date(dateBegin), Date(dateEnd));

            rules.Should().HaveCount(isReturned ? 1 : 0);
        }

        [Fact]
        public async Task GetRulesAsync_RuleWithoutDateEnd_NeverEnds()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1));

            var rules = await dataSource.GetRulesAsync(Ruleset, Date("2999-01-01T00:00:00Z"), Date("2999-01-01T00:00:00Z"));

            rules.Should().ContainSingle().Which.DateEnd.Should().BeNull();
        }

        [Fact]
        public async Task GetRulesAsync_RulesInOtherRulesets_AreNotReturned()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1));
            await AddAsync(dataSource, CreateRule("B", 1, OtherRuleset));

            (await GetAllAsync(dataSource, Ruleset)).Select(r => r.Name).Should().Equal("A");
        }

        [Theory]
        [InlineData(null, null, null, "A,B,C")]
        [InlineData(Ruleset, null, null, "A,B")]
        [InlineData(null, "B", null, "B")]
        [InlineData(null, "b", null, "")] // Names are case-sensitive.
        [InlineData(null, null, 1, "A,C")]
        [InlineData(Ruleset, null, 1, "A")]
        [InlineData(Ruleset, "B", 2, "B")]
        [InlineData(Ruleset, "B", 1, "")]
        [InlineData(null, null, 9, "")]
        public async Task GetRulesByAsync_Filters_ReturnRulesThatMatchAllOfThem(string? ruleset, string? name, int? priority, string expectedNames)
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2));
            await AddAsync(dataSource, CreateRule("C", 1, OtherRuleset));

            var rules = await dataSource.GetRulesByAsync(new RulesFilterArgs { Ruleset = ruleset, Name = name, Priority = priority });

            string.Join(',', rules.Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal)).Should().Be(expectedNames);
        }

        [Fact]
        public async Task SaveRulesAsync_NewRule_KeepsDatesPriorityAndActive()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            var dateBegin = Date("2020-01-10T10:11:12.345Z");
            var dateEnd = Date("2020-01-20T20:21:22.678Z");

            await AddAsync(dataSource, CreateRule("A", 7, dateBegin: dateBegin, dateEnd: dateEnd, active: false));

            var rule = (await GetAllAsync(dataSource)).Should().ContainSingle().Subject;
            rule.Name.Should().Be("A");
            rule.Ruleset.Should().Be(Ruleset);
            rule.DateBegin.Should().Be(dateBegin);
            rule.DateEnd.Should().Be(dateEnd);
            rule.Priority.Should().Be(7);
            rule.Active.Should().BeFalse();
            rule.RootCondition.Should().BeNull();
        }

        [Theory]
        [MemberData(nameof(OperatorsWithOperand))]
        public async Task SaveRulesAsync_ConditionWithOperator_KeepsOperator(Operators @operator, object operand)
        {
            var node = await this.SaveAndReadConditionAsync(new ValueConditionNode("Condition", @operator, new Operand(operand)));

            var valueNode = node.Should().BeOfType<ValueConditionNode>().Subject;
            valueNode.Condition.Should().Be("Condition");
            valueNode.Operator.Should().Be(@operator);
        }

        [Theory]
        [MemberData(nameof(Operands))]
        public async Task SaveRulesAsync_ConditionWithOperand_KeepsValueAndDataType(
            Operators @operator, object value, DataTypes dataType, Cardinalities cardinality)
        {
            var node = await this.SaveAndReadConditionAsync(new ValueConditionNode("Condition", @operator, new Operand(value)));

            var operand = node.Should().BeOfType<ValueConditionNode>().Subject.RightOperand;
            operand.DataType.Should().Be(dataType);
            operand.Cardinality.Should().Be(cardinality);
            if (cardinality == Cardinalities.One)
            {
                operand.Value.Should().Be(value);
            }
            else
            {
                operand.Value.Should().BeAssignableTo<IEnumerable>().Which.Cast<object>().Should().Equal(((IEnumerable)value).Cast<object>());
            }
        }

        [Fact]
        public async Task SaveRulesAsync_NestedConditions_KeepsTreeInOrder()
        {
            var tree = ConditionNodeFactory.CreateComposedNode(LogicalOperators.And, and => and
                .Value("A", Operators.Equal, 1)
                .Or(or => or
                    .Value("B", Operators.Equal, 2)
                    .Xor(xor => xor
                        .Value("C", Operators.Equal, 3)
                        .Value("D", Operators.Equal, 4)))
                .Value("E", Operators.Equal, 5));

            var node = await this.SaveAndReadConditionAsync(tree);

            Describe(node).Should().Be("And(A=1,Or(B=2,Xor(C=3,D=4)),E=5)");
        }

        [Fact]
        public async Task SaveRulesAsync_ConditionsNested31Deep_KeepsTree()
        {
            IConditionNode tree = new ValueConditionNode("A", Operators.Equal, new Operand(1));
            for (var i = 0; i < 31; i++)
            {
                tree = new ComposedConditionNode(LogicalOperators.And, new[] { tree, new ValueConditionNode("B", Operators.Equal, new Operand(i)) });
            }

            var node = await this.SaveAndReadConditionAsync(tree);

            Describe(node).Should().Be(Describe(tree));
        }

        [Fact]
        public async Task SaveRulesAsync_ConditionsWithProperties_KeepsProperties()
        {
            var valueNode = new ValueConditionNode("A", Operators.Equal, new Operand(1));
            valueNode.Properties["Text"] = "value";
            valueNode.Properties["Number"] = 5;
            var composedNode = new ComposedConditionNode(
                LogicalOperators.And,
                new[] { valueNode, new ValueConditionNode("B", Operators.Equal, new Operand(2)) });
            composedNode.Properties["Flag"] = true;

            var node = await this.SaveAndReadConditionAsync(composedNode);

            var readNode = node.Should().BeOfType<ComposedConditionNode>().Subject;
            var readChildNodes = readNode.ChildConditionNodes.ToArray();
            readNode.Properties.Should().Equal(new Dictionary<string, object> { ["Flag"] = true });
            readChildNodes[0].Properties.Should().Equal(new Dictionary<string, object> { ["Text"] = "value", ["Number"] = 5 });
            readChildNodes[1].Properties.Should().BeEmpty();
        }

        [Fact]
        public Task SaveRulesAsync_StringContent_IsKept() => this.AssertContentIsKeptAsync("São Tomé \"quoted\" 日本");

        [Fact]
        public Task SaveRulesAsync_IntegerContent_IsKept() => this.AssertContentIsKeptAsync(42);

        [Fact]
        public Task SaveRulesAsync_LongContent_IsKept() => this.AssertContentIsKeptAsync(9_000_000_000L);

        [Fact]
        public Task SaveRulesAsync_DoubleContent_IsKept() => this.AssertContentIsKeptAsync(0.1d);

        [Fact]
        public Task SaveRulesAsync_DateTimeOffsetContent_IsKept()
            => this.AssertContentIsKeptAsync(new DateTimeOffset(2020, 1, 10, 10, 11, 12, TimeSpan.FromHours(1)));

        [Fact]
        public Task SaveRulesAsync_TimeSpanContent_IsKept() => this.AssertContentIsKeptAsync(TimeSpan.FromMinutes(90));

        [Fact]
        public Task SaveRulesAsync_DecimalContent_IsKept() => this.AssertContentIsKeptAsync(99.90m);

        [Fact]
        public Task SaveRulesAsync_BooleanContent_IsKept() => this.AssertContentIsKeptAsync(true);

        [Fact]
        public Task SaveRulesAsync_DateContent_IsKept() => this.AssertContentIsKeptAsync(Date("2020-01-10T10:11:12.345Z"));

        [Fact]
        public Task SaveRulesAsync_GuidContent_IsKept() => this.AssertContentIsKeptAsync(Guid.Parse("0a1b2c3d-4e5f-6071-8293-a4b5c6d7e8f9"));

        [Fact]
        public Task SaveRulesAsync_EnumContent_IsKept() => this.AssertContentIsKeptAsync(Color.Green);

        [Fact]
        public Task SaveRulesAsync_ObjectContent_IsKept() => this.AssertContentIsKeptAsync(new Discount
        {
            Name = "Summer",
            Rate = 12.5m,
            Uses = 3,
            Enabled = true,
            Id = Guid.Parse("0a1b2c3d-4e5f-6071-8293-a4b5c6d7e8f9"),
            Color = Color.Green,
        });

        [Fact]
        public async Task SaveRulesAsync_ExpandoObjectContent_CanBeReadAsClass()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            IDictionary<string, object?> content = new System.Dynamic.ExpandoObject();
            content["Name"] = "Summer";
            content["Rate"] = 12.5m;
            content["Uses"] = 3;
            content["Enabled"] = true;
            content["Color"] = "Green";

            await AddAsync(dataSource, CreateRule("A", 1, content: content));

            var rule = (await GetAllAsync(dataSource)).Should().ContainSingle().Subject;
            rule.ContentContainer.GetContentAs<Discount>().Should().BeEquivalentTo(new Discount
            {
                Name = "Summer",
                Rate = 12.5m,
                Uses = 3,
                Enabled = true,
                Color = Color.Green,
            });
        }

        [Fact]
        public async Task SaveRulesAsync_AllPrioritiesReversed_AreSaved()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2), CreateRule("C", 3, active: false), CreateRule("D", 4));

            await SaveAsync(dataSource, new Dictionary<string, int> { ["A"] = 4, ["B"] = 3, ["C"] = 2, ["D"] = 1 });

            DescribePriorities(await GetAllAsync(dataSource)).Should().Equal("D:1", "C:2", "B:3", "A:4");
        }

        [Fact]
        public async Task SaveRulesAsync_PriorityChangesWithNewAndUpdatedRules_SavesAllOfThem()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2), CreateRule("C", 3));
            var dateEnd = Date("2021-01-01T00:00:00Z");

            // B moves to the top and ends, and D is added in third.
            await dataSource.SaveRulesAsync(new RulesBatch(
                Ruleset,
                new[] { CreateRule("D", 3) },
                new[] { CreateRule("B", 1, dateEnd: dateEnd, active: false) },
                new Dictionary<string, int> { ["B"] = 1, ["A"] = 2, ["C"] = 4 }));

            var rules = await GetAllAsync(dataSource);
            DescribePriorities(rules).Should().Equal("B:1", "A:2", "D:3", "C:4");
            rules.Single(r => r.Name == "B").DateEnd.Should().Be(dateEnd);
            rules.Single(r => r.Name == "B").Active.Should().BeFalse();
            rules.Where(r => r.Name != "B").Should().OnlyContain(r => r.Active && r.DateEnd == null);
        }

        [Fact]
        public async Task SaveRulesAsync_SwappedPriorities_AreSaved()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2));

            await SaveAsync(dataSource, new Dictionary<string, int> { ["A"] = 2, ["B"] = 1 });

            DescribePriorities(await GetAllAsync(dataSource)).Should().Equal("B:1", "A:2");
        }

        [Fact]
        public async Task SaveRulesAsync_PriorityChanges_DoNotReachOtherRulesets()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1));
            await AddAsync(dataSource, CreateRule("B", 1, OtherRuleset));

            await SaveAsync(dataSource, new Dictionary<string, int> { ["A"] = 2 }, CreateRule("C", 1));

            DescribePriorities(await GetAllAsync(dataSource)).Should().Equal("C:1", "A:2");
            DescribePriorities(await GetAllAsync(dataSource, OtherRuleset)).Should().Equal("B:1");
        }

        [Fact]
        public async Task SaveRulesAsync_NewRulePriorityAlreadyUsed_ThrowsConflictAndSavesNothing()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2));

            // The batch was prepared before B existed.
            var act = async () => await SaveAsync(dataSource, new Dictionary<string, int> { ["A"] = 2 }, CreateRule("C", 1));

            await act.Should().ThrowAsync<RulesConflictException>();
            DescribePriorities(await GetAllAsync(dataSource)).Should().Equal("A:1", "B:2");
        }

        [Fact]
        public async Task SaveRulesAsync_NewRuleNameAlreadyUsed_ThrowsAndMovesNoPriority()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2));

            var act = async () => await SaveAsync(dataSource, new Dictionary<string, int> { ["A"] = 2, ["B"] = 3 }, CreateRule("B", 1));

            await act.Should().ThrowAsync<Exception>();
            DescribePriorities(await GetAllAsync(dataSource)).Should().Equal("A:1", "B:2");
        }

        [Fact]
        public virtual async Task SaveRulesAsync_FailureMidway_SavesNothing()
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();
            await AddAsync(dataSource, CreateRule("A", 1), CreateRule("B", 2));

            // C can be added, but B can't.
            var act = async () => await SaveAsync(
                dataSource, new Dictionary<string, int> { ["A"] = 3, ["B"] = 4 }, CreateRule("C", 1), CreateRule("B", 2));

            await act.Should().ThrowAsync<Exception>();
            DescribePriorities(await GetAllAsync(dataSource)).Should().Equal("A:1", "B:2");
        }

        /// <summary>
        /// Creates the data source to test, with no rulesets, conditions or rules.
        /// </summary>
        protected abstract Task<IRulesDataSource> CreateDataSourceAsync();

        private static ValueTask AddAsync(IRulesDataSource dataSource, params Rule[] rules)
            => dataSource.SaveRulesAsync(new RulesBatch(rules[0].Ruleset, rules, Array.Empty<Rule>(), new Dictionary<string, int>()));

        private static Rule CreateRule(
            string name,
            int priority,
            string ruleset = Ruleset,
            DateTime? dateBegin = null,
            DateTime? dateEnd = null,
            bool active = true,
            object? content = null,
            IConditionNode? rootCondition = null)
        {
            var result = Rule.Create(name)
                .InRuleset(ruleset)
                .SetContent(content ?? name)
                .Since(dateBegin ?? DefaultDateBegin)
                .Until(dateEnd)
                .WithActive(active)
                .ApplyWhen(_ => rootCondition!)
                .Build();
            result.Errors.Should().BeEmpty();
            result.Rule!.Priority = priority;
            return result.Rule;
        }

        private static DateTime Date(string value)
            => DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

        private static string Describe(IConditionNode? node) => node switch
        {
            ValueConditionNode valueNode => $"{valueNode.Condition}={valueNode.RightOperand.Value}",
            ComposedConditionNode composedNode => $"{composedNode.LogicalOperator}({string.Join(',', composedNode.ChildConditionNodes.Select(Describe))})",
            _ => string.Empty,
        };

        private static IEnumerable<string> DescribePriorities(IEnumerable<Rule> rules)
            => rules.OrderBy(r => r.Priority).Select(r => $"{r.Name}:{r.Priority}");

        private static ValueTask<IReadOnlyCollection<Rule>> GetAllAsync(IRulesDataSource dataSource, string ruleset = Ruleset)
            => dataSource.GetRulesByAsync(new RulesFilterArgs { Ruleset = ruleset });

        private static ValueTask SaveAsync(IRulesDataSource dataSource, Dictionary<string, int> priorityChanges, params Rule[] rulesToAdd)
            => dataSource.SaveRulesAsync(new RulesBatch(Ruleset, rulesToAdd, Array.Empty<Rule>(), priorityChanges));

        private async Task AssertContentIsKeptAsync<T>(T content)
            where T : notnull
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();

            await AddAsync(dataSource, CreateRule("A", 1, content: content));

            var rule = (await GetAllAsync(dataSource)).Should().ContainSingle().Subject;
            rule.ContentContainer.GetContentAs<T>().Should().BeEquivalentTo(content);

            // The rules engine updates rules it has read, and does not know the type of the content.
            await dataSource.SaveRulesAsync(new RulesBatch(Ruleset, Array.Empty<Rule>(), new[] { rule }, new Dictionary<string, int>()));

            rule = (await GetAllAsync(dataSource)).Should().ContainSingle().Subject;
            rule.ContentContainer.GetContentAs<T>().Should().BeEquivalentTo(content);
        }

        private async Task<IRulesDataSource> CreateDataSourceWithRulesetsAsync()
        {
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync(Ruleset);
            await dataSource.CreateRulesetAsync(OtherRuleset);
            return dataSource;
        }

        private async Task<IConditionNode?> SaveAndReadConditionAsync(IConditionNode conditionNode)
        {
            var dataSource = await this.CreateDataSourceWithRulesetsAsync();

            await AddAsync(dataSource, CreateRule("A", 1, rootCondition: conditionNode));

            return (await GetAllAsync(dataSource)).Should().ContainSingle().Subject.RootCondition;
        }

        public sealed class Discount
        {
            public Color Color { get; set; }

            public bool Enabled { get; set; }

            public Guid Id { get; set; }

            public string? Name { get; set; }

            public decimal Rate { get; set; }

            public int Uses { get; set; }
        }
    }
}
