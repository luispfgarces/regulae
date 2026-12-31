namespace Regulae.Providers.SqlServer.IntegrationTests.Features.Providers
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.IntegrationTests.Common.Features.Providers;
    using Regulae.Providers.SqlServer;
    using Regulae.Providers.SqlServer.Schema;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class SqlServerRulesDataSourceTests : RulesDataSourceTestsBase
    {
        private readonly SqlServerFixture fixture;

        public SqlServerRulesDataSourceTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        [Fact]
        public async Task CreateConditionAsync_NameAlreadyUsed_ThrowsInvalidOperationException()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateConditionAsync("Country", DataTypes.String);

            // Act
            var act = async () => await dataSource.CreateConditionAsync("Country", DataTypes.String);

            // Assert
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*'Country' already exists*");
        }

        [Fact]
        public async Task CreateRulesetAsync_NameAlreadyUsed_ThrowsInvalidOperationException()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync("Sales");

            // Act
            var act = async () => await dataSource.CreateRulesetAsync("Sales");

            // Assert
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*'Sales' already exists*");
        }

        [Fact]
        public async Task CreateNames_LongerThanColumns_ThrowInvalidOperationExceptionWithLimit()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync("Sales");

            // Act
            var createRuleset = async () => await dataSource.CreateRulesetAsync(new string('a', 201));
            var createCondition = async () => await dataSource.CreateConditionAsync(new string('a', 201), DataTypes.String);
            var addRule = async () => await AddAsync(dataSource, CreateRule(new string('a', 501), DateTime.UtcNow));

            // Assert
            await createRuleset.Should().ThrowAsync<InvalidOperationException>().WithMessage("*201 characters*only fits 200*");
            await createCondition.Should().ThrowAsync<InvalidOperationException>().WithMessage("*201 characters*only fits 200*");
            await addRule.Should().ThrowAsync<InvalidOperationException>().WithMessage("*501 characters*only fits 500*");
        }

        [Fact]
        public async Task GetRulesAsync_RuleSavedWithLocalDates_ReturnsUtcDates()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync("Sales");
            var dateBegin = new DateTime(2020, 7, 1, 10, 0, 0, DateTimeKind.Utc).AddTicks(1234567);
            await AddAsync(dataSource, CreateRule("A", dateBegin.ToLocalTime()));

            // Act
            var rules = await dataSource.GetRulesAsync("Sales", dateBegin.ToLocalTime(), dateBegin.ToLocalTime());

            // Assert
            var rule = rules.Should().ContainSingle().Subject;
            rule.DateBegin.Should().Be(dateBegin);
            rule.DateBegin.Kind.Should().Be(DateTimeKind.Utc);
        }

        [Fact]
        public async Task GetRulesAsync_ContentReadAsObject_ReturnsDynamicObject()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync("Sales");
            await AddAsync(dataSource, CreateRule("A", DateTime.UtcNow, new { Name = "Summer", Rate = 12.5m, Tags = new[] { "x" }, Inner = new { Uses = 3 } }));

            // Act
            var rules = await dataSource.GetRulesByAsync(new RulesFilterArgs());

            // Assert
            IDictionary<string, object?> content = rules.Single().ContentContainer.GetContentAs<object>().Should().BeOfType<ExpandoObject>().Subject;
            content["Name"].Should().Be("Summer");
            content["Rate"].Should().Be(12.5m);
            content["Tags"].Should().BeEquivalentTo(new[] { "x" });
            ((IDictionary<string, object?>)content["Inner"]!)["Uses"].Should().Be(3);
        }

        [Fact]
        public async Task SaveRulesAsync_UnknownRuleset_ThrowsInvalidOperationException()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();

            // Act
            var act = async () => await AddAsync(dataSource, CreateRule("A", DateTime.UtcNow));

            // Assert
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*'Sales' does not exist*");
        }

        [Fact]
        public async Task SaveRulesAsync_UnknownRules_ThrowInvalidOperationException()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync("Sales");

            // Act
            var changePriority = async () => await dataSource.SaveRulesAsync(
                new RulesBatch("Sales", [], [], new Dictionary<string, int> { ["A"] = 1 }));
            var update = async () => await dataSource.SaveRulesAsync(
                new RulesBatch("Sales", [], [CreateRule("A", DateTime.UtcNow)], new Dictionary<string, int>()));

            // Assert
            await changePriority.Should().ThrowAsync<InvalidOperationException>();
            await update.Should().ThrowAsync<InvalidOperationException>().WithMessage("*'A' does not exist*");
        }

        [Fact]
        public async Task CreatedAndUpdated_NewRows_HaveTheSameValue()
        {
            // Arrange
            var settings = this.fixture.NewSettings();
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(settings).Build();

            // Act
            await rulesEngine.CreateRulesetAsync("Sales");
            await rulesEngine.CreateConditionAsync("Country", DataTypes.String);
            await rulesEngine.AddRuleAsync(CreateRule("A", DateTime.UtcNow), RuleAddPriorityOption.AtSmallestNumber);

            // Assert
            foreach (var table in new[] { "Rulesets", "Conditions", "Rules" })
            {
                var (created, updated) = (await this.fixture.GetTimestampsAsync(settings.SchemaName, table)).Values.Should().ContainSingle().Subject;
                created.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
                updated.Should().Be(created);
            }
        }

        [Fact]
        public async Task Updated_RowsChanged_IsRewrittenOnlyInThem()
        {
            // Arrange
            var settings = this.fixture.NewSettings();
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(settings).Build();
            await rulesEngine.CreateRulesetAsync("Sales");
            var ruleA = CreateRule("A", DateTime.UtcNow);
            await rulesEngine.AddRuleAsync(ruleA, RuleAddPriorityOption.AtLargestNumber);
            await rulesEngine.AddRuleAsync(CreateRule("B", DateTime.UtcNow), RuleAddPriorityOption.AtLargestNumber);
            var initial = await this.fixture.GetTimestampsAsync(settings.SchemaName, "Rules");

            // Act: C takes the priority of B, which shifts. A is not changed.
            await rulesEngine.AddRuleAsync(CreateRule("C", DateTime.UtcNow), RuleAddPriorityOption.AtNumber(2));
            var afterShift = await this.fixture.GetTimestampsAsync(settings.SchemaName, "Rules");
            await rulesEngine.DeactivateRuleAsync(ruleA);
            var afterDeactivate = await this.fixture.GetTimestampsAsync(settings.SchemaName, "Rules");

            // Assert
            afterShift["A"].Should().Be(initial["A"]);
            afterShift["B"].Created.Should().Be(initial["B"].Created);
            afterShift["B"].Updated.Should().BeAfter(initial["B"].Updated);
            afterDeactivate["A"].Created.Should().Be(initial["A"].Created);
            afterDeactivate["A"].Updated.Should().BeAfter(initial["A"].Updated);
            afterDeactivate["B"].Should().Be(afterShift["B"]);
        }

        [Fact]
        public async Task GetRulesAsync_WhilePrioritiesChange_NeverReturnsHalfOfAChange()
        {
            // Arrange
            var dataSource = await this.CreateDataSourceAsync();
            await dataSource.CreateRulesetAsync("Sales");
            var rules = Enumerable.Range(1, 1000).Select(i =>
            {
                var rule = CreateRule($"Rule {i}", DateTime.UtcNow, new string('x', 2000));
                rule.Priority = i;
                return rule;
            }).ToArray();
            await dataSource.SaveRulesAsync(new RulesBatch("Sales", rules, [], new Dictionary<string, int>()));

            // Act
            var changes = Task.Run(async () =>
            {
                for (var i = 1; i <= 50; i++)
                {
                    await dataSource.SaveRulesAsync(new RulesBatch(
                        "Sales", [], [], rules.ToDictionary(r => r.Name, r => ((r.Priority + i) % rules.Length) + 1)));
                }
            });
            var distinctPriorities = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                var results = new List<int>();
                while (!changes.IsCompleted)
                {
                    var readRules = await dataSource.GetRulesByAsync(new RulesFilterArgs { Ruleset = "Sales" });
                    results.Add(readRules.Select(r => r.Priority).Distinct().Count());
                }

                return results;
            })));

            // Assert
            await changes;
            distinctPriorities.SelectMany(r => r).Should().NotBeEmpty().And.OnlyContain(count => count == rules.Length);
        }

        [Fact]
        public async Task AddRuleAsync_ManyRulesEnginesAtTheSameTime_GivesEachRuleItsOwnPriority()
        {
            // Arrange
            var settings = this.fixture.NewSettings();
            var rulesEngines = Enumerable.Range(0, 5)
                .Select(_ => RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(settings).Build())
                .ToArray();
            await rulesEngines[0].CreateRulesetAsync("Sales");

            // Act
            var results = await Task.WhenAll(Enumerable.Range(0, 50).Select(i => Task.Run(() => rulesEngines[i % 5].AddRuleAsync(
                CreateRule($"Rule {i}", DateTime.UtcNow),
                i % 2 == 0 ? RuleAddPriorityOption.AtSmallestNumber : RuleAddPriorityOption.AtLargestNumber))));

            // Assert
            results.Should().OnlyContain(r => r.IsSuccess);
            var rules = await rulesEngines[0].SearchAsync(new SearchArgs<string, string>("Sales", DateTime.MinValue, DateTime.MaxValue));
            rules.Select(r => r.Priority).Order().Should().Equal(Enumerable.Range(1, 50));
        }

        protected override async Task<IRulesDataSource> CreateDataSourceAsync()
        {
            var settings = this.fixture.NewSettings();
            var nameLimits = await new SqlServerSchemaManager(settings.ConnectionString!, settings.SchemaName)
                .InitializeAsync(SchemaManagement.CreateOrUpgrade);
            return new SqlServerProviderRulesDataSource(settings.ConnectionString!, settings.SchemaName, nameLimits);
        }

        private static ValueTask AddAsync(IRulesDataSource dataSource, Rule rule)
            => dataSource.SaveRulesAsync(new RulesBatch("Sales", [rule], [], new Dictionary<string, int>()));

        private static Rule CreateRule(string name, DateTime dateBegin, object? content = null)
        {
            var rule = Rule.Create(name).InRuleset("Sales").SetContent(content ?? name).Since(dateBegin).Build().Rule!;
            rule.Priority = 1;
            return rule;
        }
    }
}
