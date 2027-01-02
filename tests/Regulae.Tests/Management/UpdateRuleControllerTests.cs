namespace Regulae.Tests.Management
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using FluentValidation;
    using FluentValidation.Results;
    using Moq;
    using Regulae;
    using Regulae.Management;
    using Regulae.Source;
    using Regulae.Validation;
    using Xunit;

    public class UpdateRuleControllerTests
    {
        [Fact]
        public async Task ValidateUpdateRuleAsync_ReturnsFailure_WhenInvalid()
        {
            // Arrange
            var rule = CreateRule(1);
            var rulesSource = CreateRulesSource(rule);
            var validatorProvider = new Mock<IValidatorProvider>();

            var failures = new[] { new ValidationFailure("Prop", "msg") { ErrorCode = "E1" } };
            var validationResult = new ValidationResult(failures);
            var ruleValidator = new Mock<IValidator<Rule>>();
            ruleValidator.Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<Rule>>(), default))
                .ReturnsAsync(validationResult);

            validatorProvider.Setup(v => v.GetValidatorFor<Rule>())
                .Returns(ruleValidator.Object);

            var sut = new UpdateRuleController(rulesSource, validatorProvider.Object);

            // Act
            var result = await sut.ValidateUpdateRuleAsync(rule);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Errors.Should().HaveCount(1);
            result.Errors.First().Code.Should().Be("E1");
        }

        [Fact]
        public async Task ValidateUpdateRuleAsync_ReturnsSuccess_WhenValid()
        {
            // Arrange
            var rule = CreateRule(1);
            var rulesSource = CreateRulesSource(rule);
            var validatorProvider = new Mock<IValidatorProvider>();

            var validationResult = new ValidationResult();
            var ruleValidator = new Mock<IValidator<Rule>>();
            ruleValidator.Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<Rule>>(), default))
                .ReturnsAsync(validationResult);

            validatorProvider.Setup(v => v.GetValidatorFor<Rule>())
                .Returns(ruleValidator.Object);

            var sut = new UpdateRuleController(rulesSource, validatorProvider.Object);

            // Act
            var result = await sut.ValidateUpdateRuleAsync(rule);

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Errors.Should().BeEmpty();
        }

        [Fact]
        public async Task UpdateRuleAsync_ExecutesManagementOperations()
        {
            // Arrange
            var rule = Rule.Create("r").InRuleset("rs").SetContent("c").Since(DateTime.UtcNow).Build().Rule;
            var rulesSource = new Mock<IRulesSource>();
            rulesSource.Setup(x => x.GetRulesFilteredAsync(It.IsAny<GetRulesFilteredArgs>()))
                .ReturnsAsync([rule]);
            RulesBatch batch = null;
            rulesSource.Setup(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()))
                .Callback<SaveRulesArgs>(args => batch = args.Batch)
                .Returns(new ValueTask());

            var validatorProvider = Mock.Of<IValidatorProvider>();

            var sut = new UpdateRuleController(rulesSource.Object, validatorProvider);

            var updated = Rule.Create("r").InRuleset("rs").SetContent("c").Since(DateTime.UtcNow).Until(DateTime.UtcNow.AddHours(2)).Build().Rule;

            // Act
            var result = await sut.UpdateRuleAsync(updated);

            // Assert
            result.IsSuccess.Should().BeTrue();
            rulesSource.Verify(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()), Times.Once);
            batch.RulesToUpdate.Should().ContainSingle().Which.Should().BeEquivalentTo(new { updated.Name, updated.Priority, updated.DateEnd, updated.Active });
            batch.RulesToAdd.Should().BeEmpty();
            batch.PriorityChanges.Should().BeEmpty();
        }

        [Theory]
        [InlineData(1, 3, new[] { "r1:3", "r2:1", "r3:2" })]
        [InlineData(4, 2, new[] { "r4:2", "r2:3", "r3:4" })]
        [InlineData(2, 9, new[] { "r2:9", "r3:2", "r4:3" })]
        public async Task UpdateRuleAsync_PriorityChanged_SavesAllPriorityChangesInOneBatch(int from, int to, string[] expectedChanges)
        {
            // Arrange
            Rule[] rules = [CreateRule(1), CreateRule(2), CreateRule(3), CreateRule(4)];
            var rulesSource = new Mock<IRulesSource>();
            rulesSource.Setup(x => x.GetRulesFilteredAsync(It.IsAny<GetRulesFilteredArgs>())).ReturnsAsync(rules);
            RulesBatch batch = null;
            rulesSource.Setup(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()))
                .Callback<SaveRulesArgs>(args => batch = args.Batch)
                .Returns(new ValueTask());
            var sut = new UpdateRuleController(rulesSource.Object, Mock.Of<IValidatorProvider>());
            var updated = CreateRule(from);
            updated.Priority = to;

            // Act
            await sut.UpdateRuleAsync(updated);

            // Assert
            rulesSource.Verify(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()), Times.Once);
            batch.PriorityChanges.Select(x => $"{x.Key}:{x.Value}").Should().BeEquivalentTo(expectedChanges);
            batch.RulesToUpdate.Should().ContainSingle().Which.Should().BeEquivalentTo(new { updated.Name, updated.Priority, updated.DateEnd, updated.Active });
        }

        [Theory]
        [InlineData("r2")]
        [InlineData("R1")]
        public async Task ValidateUpdateRuleAsync_RuleDoesNotExist_ReturnsFailure(string storedRuleName)
        {
            // Arrange
            var storedRule = Rule.Create(storedRuleName).InRuleset("rs").SetContent("c").Since(DateTime.UtcNow).Build().Rule;
            var sut = new UpdateRuleController(CreateRulesSource(storedRule), Mock.Of<IValidatorProvider>());

            // Act
            var result = await sut.ValidateUpdateRuleAsync(CreateRule(1));

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("R0008");
        }

        [Theory]
        [InlineData(new[] { "r3", "r1", "r2" }, new[] { "r3:1", "r1:2", "r2:3" })]
        [InlineData(new[] { "r1", "r3", "r2" }, new[] { "r3:2", "r2:3" })]
        public async Task ReorderRulesAsync_AllRules_SavesOnlyChangedPrioritiesInOneBatch(string[] ruleNames, string[] expectedChanges)
        {
            // Arrange
            var rulesSource = CreateRulesSourceWithRuleset(CreateRule(1), CreateRule(2), CreateRule(3));
            RulesBatch batch = null;
            rulesSource.Setup(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()))
                .Callback<SaveRulesArgs>(args => batch = args.Batch)
                .Returns(new ValueTask());
            var sut = new UpdateRuleController(rulesSource.Object, Mock.Of<IValidatorProvider>());

            // Act
            var result = await sut.ReorderRulesAsync("rs", ruleNames);

            // Assert
            result.IsSuccess.Should().BeTrue();
            rulesSource.Verify(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()), Times.Once);
            batch.Ruleset.Should().Be("rs");
            batch.PriorityChanges.Select(x => $"{x.Key}:{x.Value}").Should().BeEquivalentTo(expectedChanges);
            batch.RulesToAdd.Should().BeEmpty();
            batch.RulesToUpdate.Should().BeEmpty();
        }

        [Fact]
        public async Task ReorderRulesAsync_SameOrder_SavesNothing()
        {
            // Arrange
            var rulesSource = CreateRulesSourceWithRuleset(CreateRule(1), CreateRule(2));
            var sut = new UpdateRuleController(rulesSource.Object, Mock.Of<IValidatorProvider>());

            // Act
            var result = await sut.ReorderRulesAsync("rs", ["r1", "r2"]);

            // Assert
            result.IsSuccess.Should().BeTrue();
            rulesSource.Verify(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()), Times.Never);
        }

        [Theory]
        [InlineData(new[] { "r2" }, "r1")]
        [InlineData(new[] { "r2", "r1", "r2" }, "r2")]
        [InlineData(new[] { "r2", "r1", "r9" }, "r9")]
        [InlineData(new[] { "r2", "r1", "R1" }, "R1")]
        [InlineData(new[] { "r2", "r1", null }, "")]
        public async Task ReorderRulesAsync_NamesDoNotMatchRules_FailsAndSavesNothing(string[] ruleNames, string nameInError)
        {
            // Arrange
            var rulesSource = CreateRulesSourceWithRuleset(CreateRule(1), CreateRule(2));
            var sut = new UpdateRuleController(rulesSource.Object, Mock.Of<IValidatorProvider>());

            // Act
            var result = await sut.ReorderRulesAsync("rs", ruleNames);

            // Assert
            result.IsSuccess.Should().BeFalse();
            var error = result.Errors.Should().ContainSingle().Subject;
            error.Code.Should().Be("R0029");
            error.Message.Should().Contain($"'{nameInError}'");
            rulesSource.Verify(x => x.SaveRulesAsync(It.IsAny<SaveRulesArgs>()), Times.Never);
        }

        [Fact]
        public async Task ReorderRulesAsync_RulesetDoesNotExist_Fails()
        {
            // Arrange
            var rulesSource = CreateRulesSourceWithRuleset();
            var sut = new UpdateRuleController(rulesSource.Object, Mock.Of<IValidatorProvider>());

            // Act
            var result = await sut.ReorderRulesAsync("other", []);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("R0006");
        }

        private static Mock<IRulesSource> CreateRulesSourceWithRuleset(params Rule[] rules)
        {
            var rulesSource = new Mock<IRulesSource>();
            rulesSource.Setup(x => x.GetRulesetsAsync(It.IsAny<GetRulesetsArgs>()))
                .ReturnsAsync(new Dictionary<string, Ruleset> { ["rs"] = new Ruleset("rs", DateTime.UtcNow) });
            rulesSource.Setup(x => x.GetRulesFilteredAsync(It.Is<GetRulesFilteredArgs>(a => a.Ruleset == "rs" && a.Name == null && a.Priority == null)))
                .ReturnsAsync(rules);
            return rulesSource;
        }

        private static IRulesSource CreateRulesSource(params Rule[] rules)
            => Mock.Of<IRulesSource>(x => x.GetRulesFilteredAsync(It.IsAny<GetRulesFilteredArgs>()) == new ValueTask<IReadOnlyCollection<Rule>>(rules));

        private static Rule CreateRule(int priority)
        {
            var rule = Rule.Create($"r{priority}").InRuleset("rs").SetContent("c").Since(DateTime.UtcNow).Build().Rule;
            rule.Priority = priority;
            return rule;
        }
    }
}
