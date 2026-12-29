namespace Regulae.Tests.Management.Operations
{
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae.Management;
    using Regulae.Management.Operations;
    using Xunit;

    public class AddRuleManagementOperationTests
    {
        [Fact]
        public async Task ApplyAsync_AppendsRuleAndAddsItToTheBatch()
        {
            // Arrange
            var batchBuilder = new RulesBatchBuilder("rs");
            var rule = Rule.Create("r2").InRuleset("rs").SetContent("c").Since(System.DateTime.UtcNow).Build().Rule;
            var op = new AddRuleManagementOperation(batchBuilder, rule);

            var initial = new[] { Rule.Create("a").InRuleset("rs").SetContent("c").Since(System.DateTime.UtcNow).Build().Rule };

            // Act
            var result = await op.ApplyAsync(initial);

            // Assert
            result.Should().Contain(rule);
            batchBuilder.Build().RulesToAdd.Should().ContainSingle().Which.Should().BeSameAs(rule);
        }
    }
}
