namespace Regulae.WebUI.Tests.Authorization
{
    using FluentAssertions;
    using Regulae.WebUI.Authorization;
    using Xunit;

    public class WebUIActionNamesTests
    {
        [Theory]
        [InlineData("*", WebUIActions.All)]
        [InlineData("Rules.Match", WebUIActions.RulesMatch)]
        [InlineData("rules.match", WebUIActions.RulesMatch)]
        [InlineData(" Rules.Search ", WebUIActions.RulesSearch)]
        [InlineData("Rules.Import", WebUIActions.RulesImport)]
        [InlineData("Rules.ReadOnly", WebUIActions.ReadOnly)]
        public void TryParse_GivenKnownName_ReturnsActions(string name, WebUIActions expected)
        {
            // Act
            var parsed = WebUIActionNames.TryParse(name, out var actual);

            // Assert
            parsed.Should().BeTrue();
            actual.Should().Be(expected);
        }

        [Theory]
        [InlineData("Conditions.Read")]
        [InlineData("Rules")]
        [InlineData("")]
        [InlineData(null)]
        public void TryParse_GivenUnknownName_ReturnsFalse(string? name)
        {
            // Act
            var parsed = WebUIActionNames.TryParse(name!, out var actual);

            // Assert
            parsed.Should().BeFalse();
            actual.Should().Be(WebUIActions.None);
        }

        [Fact]
        public void ReadOnly_DoesNotIncludeExportOrWriteActions()
        {
            // Assert
            WebUIActions.ReadOnly.Should().NotHaveFlag(WebUIActions.RulesExport);
            WebUIActions.ReadOnly.Should().NotHaveFlag(WebUIActions.RulesCreate);
            WebUIActions.ReadOnly.Should().NotHaveFlag(WebUIActions.InstanceViewOptions);
        }
    }
}
