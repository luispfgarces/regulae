namespace Regulae.WebUI.Tests.Authorization
{
    using FluentAssertions;
    using Regulae.WebUI.Authorization;
    using Xunit;

    public class WildcardPatternTests
    {
        [Theory]
        [InlineData("*", "Anything", true)]
        [InlineData("*", "", true)]
        [InlineData("Discounts", "Discounts", true)]
        [InlineData("Discounts", "discounts", false)]
        [InlineData("Discount*", "DiscountsEurope", true)]
        [InlineData("Discount*", "Discount", true)]
        [InlineData("Discount*", "Pricing", false)]
        [InlineData("*Europe", "DiscountsEurope", true)]
        [InlineData("*Europe", "DiscountsAsia", false)]
        [InlineData("D*s*e", "DiscountsEurope", true)]
        [InlineData("D*x*e", "DiscountsEurope", false)]
        [InlineData("", "Discounts", false)]
        [InlineData(null, "Discounts", false)]
        [InlineData("*", null, false)]
        public void IsMatch_GivenPatternAndValue_ReturnsExpected(string? pattern, string? value, bool expected)
        {
            // Act
            var actual = WildcardPattern.IsMatch(pattern!, value!);

            // Assert
            actual.Should().Be(expected);
        }
    }
}
