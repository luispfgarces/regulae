namespace Regulae.WebUI.Tests.Export
{
    using System;
    using FluentAssertions;
    using Regulae.WebUI.Export;
    using Xunit;

    public class ExportFileNamesTests
    {
        [Theory]
        [InlineData(new[] { "Discounts" }, "Discounts-2027-01-02")]
        [InlineData(new[] { "Discounts", "Taxes" }, "My instance-2027-01-02")]
        [InlineData(new[] { "a/b\\c:d" }, "a-b-c-d-2027-01-02")]
        public void Create_GivenRulesets_ReturnsValidFileName(string[] rulesets, string expected)
        {
            // Act
            var actual = ExportFileNames.Create("My instance", rulesets, new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc));

            // Assert
            actual.Should().Be(expected);
        }
    }
}
