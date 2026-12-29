namespace Regulae.Tests.Providers.InMemory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.Providers.InMemory.DataModel;
    using Xunit;

    public class InMemoryRulesStorageTests
    {
        [Fact]
        public void CreateRuleset_AddsNewRuleset()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();

            // Act
            storage.CreateRuleset("rs1");

            // Assert
            var rulesets = storage.GetRulesets();

            rulesets.Should().ContainSingle(r => r.Name == "rs1");
        }

        [Fact]
        public void CreateRuleset_WhenExists_DoesNotThrowButDoesNotDuplicate()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();

            // Act
            storage.CreateRuleset("rs2");
            storage.CreateRuleset("rs2");

            // Assert
            var rulesets = storage.GetRulesets();
            rulesets.Should().ContainSingle(r => r.Name == "rs2");
        }

        [Fact]
        public void CreateCondition_AddsCondition_AndThrowsWhenDuplicate()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();

            // Act
            storage.CreateCondition("c1", DataTypes.String);
            Action act = () => storage.CreateCondition("c1", DataTypes.String);

            // Assert
            act.Should().Throw<InvalidOperationException>();

            var conditions = storage.GetConditions();
            conditions.Should().ContainKey("c1");
            conditions["c1"].DataType.Should().Be(DataTypes.String);
        }

        [Fact]
        public void SaveRules_AddsAndOrdersByPriority_AndThrowsOnDuplicateName()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rset");

            var now = DateTime.UtcNow;
            var r1 = new RuleDataModel { Name = "A", Priority = 10, DateBegin = now.AddDays(-1), Ruleset = "rset", Content = new object() };
            var r2 = new RuleDataModel { Name = "B", Priority = 5, DateBegin = now.AddDays(-1), Ruleset = "rset", Content = new object() };
            var r3 = new RuleDataModel { Name = "C", Priority = 7, DateBegin = now.AddDays(-1), Ruleset = "rset", Content = new object() };

            // Act 1
            AddRule(storage, r1);
            AddRule(storage, r2);
            AddRule(storage, r3);

            // Assert 1
            var rules = storage.GetRulesBy("rset").ToList();
            rules.Should().HaveCount(3);
            // should be ordered by Priority ascending
            rules[0].Name.Should().Be("B");
            rules[1].Name.Should().Be("C");
            rules[2].Name.Should().Be("A");

            // Act 2 - try to add rule with
            // duplicate name
            Action act = () => AddRule(storage, new RuleDataModel { Name = "A", Priority = 1, DateBegin = DateTime.UtcNow, Ruleset = "rset", Content = new object() });

            // Assert 2
            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void SaveRules_ReplacesAndReorders_ThrowsWhenNotExist()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rsu");

            var now = DateTime.UtcNow;
            var r1 = new RuleDataModel { Name = "A", Priority = 1, DateBegin = now.AddDays(-1), Ruleset = "rsu", Content = new object() };
            var r2 = new RuleDataModel { Name = "B", Priority = 2, DateBegin = now.AddDays(-1), Ruleset = "rsu", Content = new object() };
            AddRule(storage, r1);
            AddRule(storage, r2);

            // update A to priority 5
            var updated = new RuleDataModel { Name = "A", Priority = 5, DateBegin = now.AddDays(-1), Ruleset = "rsu", Content = new object() };

            // Act 1
            UpdateRule(storage, updated);

            // Assert 1
            var rules = storage.GetRulesBy("rsu").ToList();
            rules[0].Name.Should().Be("B");
            rules[1].Name.Should().Be("A");

            // Act 2 - try to update non-existing rule
            Action act = () => UpdateRule(storage, new RuleDataModel { Name = "X", Priority = 1, DateBegin = DateTime.UtcNow, Ruleset = "rsu", Content = new object() });

            // Assert 2
            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void GetRulesBy_GivenNoChanges_ReturnsSameSnapshotAndChangesInvalidateIt()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rsn");
            var now = DateTime.UtcNow;
            AddRule(storage, new RuleDataModel { Name = "A", Priority = 1, DateBegin = now, Ruleset = "rsn", Content = new object() });

            // Act
            var snapshot1 = storage.GetRulesBy("rsn");
            var snapshot2 = storage.GetRulesBy("rsn");
            AddRule(storage, new RuleDataModel { Name = "B", Priority = 2, DateBegin = now, Ruleset = "rsn", Content = new object() });
            var snapshot3 = storage.GetRulesBy("rsn");
            UpdateRule(storage, new RuleDataModel { Name = "A", Priority = 3, DateBegin = now, Ruleset = "rsn", Content = new object() });
            var snapshot4 = storage.GetRulesBy("rsn");

            // Assert
            snapshot2.Should().BeSameAs(snapshot1);
            snapshot1.Select(r => r.Name).Should().Equal("A");
            snapshot3.Should().NotBeSameAs(snapshot1);
            snapshot3.Select(r => r.Name).Should().Equal("A", "B");
            snapshot4.Should().NotBeSameAs(snapshot3);
            snapshot4.Select(r => r.Name).Should().Equal("B", "A");
        }

        [Fact]
        public void GetRulesBy_WhenRulesetMissing_Throws()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();

            // Act
            Action act = () => storage.GetRulesBy("missing");

            // Assert
            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void SaveRules_FailsMidway_KeepsRulesetAsItWas()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rs");
            AddRule(storage, CreateRule("A", 1));
            AddRule(storage, CreateRule("B", 2));
            var snapshotBefore = storage.GetRulesBy("rs");

            // Act
            Action act = () => storage.SaveRules(
                "rs",
                new Dictionary<string, int> { ["A"] = 2, ["B"] = 3 },
                [],
                [CreateRule("C", 1), CreateRule("B", 4)]);

            // Assert
            act.Should().Throw<InvalidOperationException>();
            storage.GetRulesBy("rs").Should().BeSameAs(snapshotBefore);
            storage.GetAllRules().Select(r => $"{r.Name}:{r.Priority}").Should().Equal("A:1", "B:2");
        }

        [Fact]
        public void SaveRules_PriorityChanges_DoNotChangeEarlierSnapshots()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rs");
            AddRule(storage, CreateRule("A", 1));
            AddRule(storage, CreateRule("B", 2));
            var snapshotBefore = storage.GetRulesBy("rs");

            // Act
            storage.SaveRules("rs", new Dictionary<string, int> { ["A"] = 2, ["B"] = 1 }, [], []);

            // Assert
            snapshotBefore.Select(r => $"{r.Name}:{r.Priority}").Should().Equal("A:1", "B:2");
            storage.GetRulesBy("rs").Select(r => $"{r.Name}:{r.Priority}").Should().Equal("B:1", "A:2");
        }

        [Fact]
        public void SaveRules_PriorityChangeOfMissingRule_Throws()
        {
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rs");

            Action act = () => storage.SaveRules("rs", new Dictionary<string, int> { ["X"] = 1 }, [], []);

            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void SaveRules_NewPriorityAlreadyInUse_ThrowsConflictAndKeepsRuleset()
        {
            // Arrange
            var storage = new InMemoryRulesStorage();
            storage.CreateRuleset("rs");
            AddRule(storage, CreateRule("A", 1));

            // Act
            Action act = () => AddRule(storage, CreateRule("B", 1));

            // Assert
            act.Should().Throw<RulesConflictException>();
            storage.GetRulesBy("rs").Select(r => r.Name).Should().Equal("A");
        }

        private static void AddRule(InMemoryRulesStorage storage, RuleDataModel rule)
            => storage.SaveRules(rule.Ruleset, new Dictionary<string, int>(), [], [rule]);

        private static RuleDataModel CreateRule(string name, int priority)
            => new() { Name = name, Priority = priority, DateBegin = DateTime.UtcNow, Ruleset = "rs", Content = new object() };

        private static void UpdateRule(InMemoryRulesStorage storage, RuleDataModel rule)
            => storage.SaveRules(rule.Ruleset, new Dictionary<string, int>(), [rule], []);
    }
}
