namespace Regulae.WebUI.Tests.Editing
{
    using System;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Moq;
    using Regulae;
    using Regulae.Providers.InMemory;
    using Regulae.WebUI.Editing;
    using Xunit;

    public class CreateRulesetFormTests
    {
        [Fact]
        public async Task SaveAsync_NewName_CreatesRulesetWithoutSurroundingSpaces()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            var form = new CreateRulesetForm { Name = " Sales " };

            var isSaved = await form.SaveAsync(rulesEngine);

            isSaved.Should().BeTrue();
            form.Errors.Should().BeEmpty();
            form.Name.Should().Be("Sales");
            (await rulesEngine.GetRulesetsAsync()).Keys.Should().Equal("Sales");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("  ")]
        public async Task SaveAsync_NoName_ShowsErrorWithoutCallingEngine(string name)
        {
            var rulesEngine = new Mock<IRulesEngine>(MockBehavior.Strict);
            var form = new CreateRulesetForm { Name = name };

            var isSaved = await form.SaveAsync(rulesEngine.Object);

            isSaved.Should().BeFalse();
            form.Errors.Should().Equal("Enter a name for the ruleset.");
        }

        [Fact]
        public async Task SaveAsync_RejectedThenFixed_ClearsErrors()
        {
            var rulesEngine = RulesEngineBuilder.CreateRulesEngine().SetInMemoryDataSource().Build();
            await rulesEngine.CreateRulesetAsync("Sales");
            var form = new CreateRulesetForm { Name = "Sales" };

            var isFirstSaved = await form.SaveAsync(rulesEngine);
            var firstErrors = form.Errors;
            form.Name = "Sales 2";
            var isSecondSaved = await form.SaveAsync(rulesEngine);

            isFirstSaved.Should().BeFalse();
            firstErrors.Should().ContainSingle().Which.Should().Contain("already exists");
            isSecondSaved.Should().BeTrue();
            form.Errors.Should().BeEmpty();
        }

        [Fact]
        public async Task SaveAsync_EngineThrows_ShowsErrorAndKeepsName()
        {
            var rulesEngine = new Mock<IRulesEngine>();
            rulesEngine.Setup(x => x.CreateRulesetAsync("Sales")).ThrowsAsync(new InvalidOperationException("name is too long"));
            var form = new CreateRulesetForm { Name = "Sales" };

            var isSaved = await form.SaveAsync(rulesEngine.Object);

            isSaved.Should().BeFalse();
            form.Name.Should().Be("Sales");
            form.Errors.Should().ContainSingle().Which.Should().Contain("name is too long");
        }
    }
}
