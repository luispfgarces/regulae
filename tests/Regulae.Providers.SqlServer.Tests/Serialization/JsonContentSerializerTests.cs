namespace Regulae.Providers.SqlServer.Tests.Serialization
{
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.SqlServer.Serialization;
    using Xunit;

    public class JsonContentSerializerTests
    {
        [Theory]
        [InlineData("5", 5)]
        [InlineData("5000000000", 5000000000L)]
        [InlineData("1E-30", 1E-30d)]
        [InlineData("true", true)]
        [InlineData("\"a\"", "a")]
        [InlineData("null", null)]
        public void Deserialize_GivenObjectType_UsesClosestType(string json, object? expected)
        {
            // Act
            var content = new JsonContentSerializer().Deserialize(json, typeof(object));

            // Assert
            content.Should().Be(expected);
        }

        [Fact]
        public void Deserialize_GivenOtherType_ThrowsContentTypeException()
        {
            // Act
            var act = () => new JsonContentSerializer().Deserialize("\"a\"", typeof(int));

            // Assert
            act.Should().Throw<ContentTypeException>();
        }
    }
}
