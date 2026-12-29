namespace Regulae.Tests.Management
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Moq;
    using Regulae;
    using Regulae.Management;
    using Regulae.Source;
    using Xunit;

    public class ManagementOperationsControllerTests
    {
        [Fact]
        public async Task AddRule_AddsAndExecutes()
        {
            // Arrange
            var ruleset = "rs";
            var rule = Rule.Create("r1").InRuleset(ruleset).SetContent("c").Since(DateTime.UtcNow).Build().Rule;
            var rulesSourceMock = new Mock<IRulesSource>();

            rulesSourceMock.Setup(x => x.GetRulesFilteredAsync(It.IsAny<GetRulesFilteredArgs>()))
                .ReturnsAsync([]);

            rulesSourceMock.Setup(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()))
                .Returns(new ValueTask())
                .Verifiable();

            var controller = new ManagementOperationsController(rulesSourceMock.Object, ruleset);

            // Act
            controller.AddRule(rule);
            await controller.ExecuteOperationsAsync();

            // Assert
            rulesSourceMock.Verify(x => x.GetRulesFilteredAsync(It.Is<GetRulesFilteredArgs>(g => g.Ruleset == ruleset)), Times.Once);
            rulesSourceMock.Verify(x => x.SaveRulesAsync(It.Is<SaveRulesArgs>(a => ReferenceEquals(a.Batch.RulesToAdd.Single(), rule))), Times.Once);
        }
    }
}
