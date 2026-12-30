namespace Regulae.Tests.Management.Operations
{
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Management;
    using Regulae.Management.Operations;
    using Xunit;

    public class SetRuleForUpdateManagementOperationTests
    {
        [Fact]
        public async Task ApplyAsync_AppliesUpdatesToExistentRule()
        {
            // Arrange
            var r1 = Rule.Create("a").InRuleset("rs").SetContent("c").Since(System.DateTime.UtcNow).Build().Rule;
            r1.Priority = 1;
            var r2 = Rule.Create("b").InRuleset("rs").SetContent("c").Since(System.DateTime.UtcNow).Build().Rule;
            r2.Priority = 2;

            var updated = Rule.Create("a").InRuleset("rs").SetContent("updated").Since(System.DateTime.UtcNow).Build().Rule;
            updated.Priority = 9;

            var op = new SetRuleForUpdateManagementOperation(new RulesBatchBuilder("rs"), updated);

            // Act
            var result = await op.ApplyAsync([r1, r2]);

            // Assert
            var updatedRule = result.Should().ContainSingle(r => r.Name == "a").Subject;
            updatedRule.Priority.Should().Be(9);
            updatedRule.ContentContainer.Should().BeSameAs(r1.ContentContainer);
            result.Should().Contain(r2);
        }
    }
}
