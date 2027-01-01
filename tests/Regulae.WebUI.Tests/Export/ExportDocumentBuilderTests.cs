namespace Regulae.WebUI.Tests.Export
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Builder;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Export;
    using Regulae.WebUI.ViewModels;
    using Xunit;

    public class ExportDocumentBuilderTests
    {
        private static readonly DateTime dateBegin = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private enum SampleEnum
        {
            SampleValue = 1,
        }

        [Fact]
        public async Task BuildFromRulesetsAsync_GivenAllRulesets_MatchesStoredExample()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();

            // Act
            var document = await CreateBuilder(rulesEngine).BuildFromRulesetsAsync(["Taxes", "Empty", "Discounts"], excludeInactiveRules: false);

            // Assert
            var json = JsonNode.Parse(ExportDocumentSerializer.Serialize(document).Json);
            foreach (var ruleset in json["Rulesets"].AsArray())
            {
                // Set by the data source when the ruleset is created.
                ruleset["Creation"].GetValue<DateTime>().Should().NotBe(default);
                ruleset["Creation"] = "creation";
            }

            json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n").Should().Be("""
                {
                  "FormatVersion": 2,
                  "ExportedAt": "2027-01-01T10:00:00Z",
                  "Scope": "Rulesets",
                  "ExcludesInactiveRules": false,
                  "Instance": {
                    "Name": "Sample",
                    "PriorityCriteria": "PrioritizeSmallestNumber"
                  },
                  "Conditions": [
                    {
                      "Name": "Amount",
                      "DataType": "Decimal"
                    },
                    {
                      "Name": "IsVip",
                      "DataType": "Boolean"
                    },
                    {
                      "Name": "Region",
                      "DataType": "Integer"
                    },
                    {
                      "Name": "Unused",
                      "DataType": "String"
                    }
                  ],
                  "Rulesets": [
                    {
                      "Name": "Discounts",
                      "Creation": "creation",
                      "Rules": [
                        {
                          "Active": true,
                          "Content": {
                            "Percentage": 10.5,
                            "Tags": [
                              "a",
                              "b"
                            ]
                          },
                          "DateBegin": "2024-01-01T00:00:00Z",
                          "DateEnd": "2025-01-01T00:00:00Z",
                          "Name": "Nested",
                          "Priority": 1,
                          "RootCondition": {
                            "ChildConditionNodes": [
                              {
                                "Condition": "IsVip",
                                "DataType": "Boolean",
                                "Operand": true,
                                "Operator": "Equal",
                                "LogicalOperator": "Eval"
                              },
                              {
                                "ChildConditionNodes": [
                                  {
                                    "Condition": "Region",
                                    "DataType": "Integer",
                                    "Operand": [
                                      1,
                                      2
                                    ],
                                    "Operator": "In",
                                    "LogicalOperator": "Eval"
                                  },
                                  {
                                    "Condition": "Amount",
                                    "DataType": "Decimal",
                                    "Operand": 9.99,
                                    "Operator": "GreaterThan",
                                    "LogicalOperator": "Eval"
                                  }
                                ],
                                "LogicalOperator": "Or"
                              }
                            ],
                            "LogicalOperator": "And"
                          }
                        },
                        {
                          "Active": false,
                          "Content": "text",
                          "DateBegin": "2024-01-01T00:00:00Z",
                          "Name": "Inactive without conditions",
                          "Priority": 2
                        }
                      ]
                    },
                    {
                      "Name": "Empty",
                      "Creation": "creation",
                      "Rules": []
                    },
                    {
                      "Name": "Taxes",
                      "Creation": "creation",
                      "Rules": [
                        {
                          "Active": true,
                          "Content": 23,
                          "DateBegin": "2024-01-01T00:00:00Z",
                          "Name": "Single condition",
                          "Priority": 1,
                          "RootCondition": {
                            "Condition": "IsVip",
                            "DataType": "Boolean",
                            "Operand": false,
                            "Operator": "Equal",
                            "LogicalOperator": "Eval"
                          }
                        }
                      ]
                    }
                  ]
                }
                """.ReplaceLineEndings("\n"));
        }

        [Fact]
        public async Task BuildFromRulesetsAsync_GivenExcludeInactiveRules_LeavesInactiveRulesOut()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();

            // Act
            var document = await CreateBuilder(rulesEngine).BuildFromRulesetsAsync(["Discounts"], excludeInactiveRules: true);

            // Assert
            document.Rulesets.Should().ContainSingle().Which.Rules.Select(r => r.Name).Should().Equal("Nested");
            document.ExcludesInactiveRules.Should().BeTrue();
        }

        [Fact]
        public async Task BuildFromRulesetsAsync_GivenSomeRulesets_IncludesOnlyUsedConditions()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();

            // Act
            var document = await CreateBuilder(rulesEngine).BuildFromRulesetsAsync(["Taxes", "Taxes", "Unknown"], excludeInactiveRules: false);

            // Assert
            document.Rulesets.Select(r => r.Name).Should().Equal("Taxes");
            document.Conditions.Select(c => c.Name).Should().Equal("IsVip");
        }

        [Fact]
        public async Task BuildFromSearchAsync_GivenRepeatedRules_GroupsDistinctRulesByRuleset()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            var taxes = (await SearchAsync(rulesEngine, "Taxes")).Select(r => r.ToViewModel());
            var discounts = (await SearchAsync(rulesEngine, "Discounts")).Select(r => r.ToViewModel());

            // Act
            var document = await CreateBuilder(rulesEngine).BuildFromSearchAsync([.. taxes, .. discounts.Reverse(), .. taxes]);

            // Assert
            document.Scope.Should().Be(ExportScopes.Search);
            document.ExcludesInactiveRules.Should().BeNull();
            document.Rulesets.Select(r => r.Name).Should().Equal("Discounts", "Taxes");
            document.Rulesets.Should().OnlyContain(r => r.Creation != null);
            document.Rulesets[0].Rules.Select(r => r.Priority).Should().Equal(1, 2);
            document.Rulesets[1].Rules.Should().ContainSingle();
            document.Conditions.Select(c => c.Name).Should().Equal("Amount", "IsVip", "Region");
        }

        [Fact]
        public async Task BuildFromRulesetsAsync_GivenEachSimpleContentType_WritesItsValue()
        {
            // Arrange
            var rulesEngine = await CreateRulesEngineAsync();
            await rulesEngine.CreateRulesetAsync("Contents");
            object[] contents = ["text", 1, 2.5m, true, dateBegin, Guid.Empty, SampleEnum.SampleValue];
            for (var i = 0; i < contents.Length; i++)
            {
                await AddRuleAsync(rulesEngine, Rule.Create($"Rule {i}").InRuleset("Contents").SetContent(contents[i]).Since(dateBegin).Build());
            }

            // Act
            var document = await CreateBuilder(rulesEngine).BuildFromRulesetsAsync(["Contents"], excludeInactiveRules: false);

            // Assert
            var json = JsonNode.Parse(ExportDocumentSerializer.Serialize(document).Json);
            json["Rulesets"][0]["Rules"].AsArray().Select(r => r["Content"].ToJsonString()).Should().Equal(
                "\"text\"",
                "1",
                "2.5",
                "true",
                "\"2024-01-01T00:00:00Z\"",
                "\"00000000-0000-0000-0000-000000000000\"",
                "\"SampleValue\"");
        }

        private static async Task AddRuleAsync(IRulesEngine rulesEngine, RuleBuilderResult ruleResult)
        {
            ruleResult.IsSuccess.Should().BeTrue();
            var result = await rulesEngine.AddRuleAsync(ruleResult.Rule, RuleAddPriorityOption.AtLargestNumber);
            result.IsSuccess.Should().BeTrue();
        }

        private static ExportDocumentBuilder CreateBuilder(IRulesEngine rulesEngine)
            => new ExportDocumentBuilder(rulesEngine, "Sample", new FixedTimeProvider());

        private static async Task<IRulesEngine> CreateRulesEngineAsync()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
                .SetInMemoryDataSource()
                .Build();
            await rulesEngine.CreateConditionAsync("IsVip", DataTypes.Boolean);
            await rulesEngine.CreateConditionAsync("Amount", DataTypes.Decimal);
            await rulesEngine.CreateConditionAsync("Region", DataTypes.Integer);
            await rulesEngine.CreateConditionAsync("Unused", DataTypes.String);
            await rulesEngine.CreateRulesetAsync("Discounts");
            await rulesEngine.CreateRulesetAsync("Empty");
            await rulesEngine.CreateRulesetAsync("Taxes");

            await AddRuleAsync(rulesEngine, Rule.Create("Nested")
                .InRuleset("Discounts")
                .SetContent(new { Percentage = 10.5m, Tags = new[] { "a", "b" } })
                .Since(dateBegin)
                .Until(dateBegin.AddYears(1))
                .ApplyWhen(c => c.And(and => and
                    .Value("IsVip", Operators.Equal, true)
                    .Or(or => or
                        .Value("Region", Operators.In, new[] { 1, 2 })
                        .Value("Amount", Operators.GreaterThan, 9.99m))))
                .Build());
            await AddRuleAsync(rulesEngine, Rule.Create("Inactive without conditions")
                .InRuleset("Discounts")
                .SetContent("text")
                .Since(dateBegin)
                .WithActive(false)
                .Build());
            await AddRuleAsync(rulesEngine, Rule.Create("Single condition")
                .InRuleset("Taxes")
                .SetContent(23)
                .Since(dateBegin)
                .ApplyWhen("IsVip", Operators.Equal, false)
                .Build());

            return rulesEngine;
        }

        private static Task<IReadOnlyCollection<Rule>> SearchAsync(IRulesEngine rulesEngine, string ruleset)
            => rulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue));

        private sealed class FixedTimeProvider : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
        }
    }
}
