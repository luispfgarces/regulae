namespace Regulae.WebUI.Tests.Export
{
    using System;
    using FluentAssertions;
    using Regulae.WebUI.Export;
    using Xunit;

    public class ExportDocumentSerializerTests
    {
        [Fact]
        public void Serialize_GivenContentsThatCannotBeWritten_ReturnsErrorPerRule()
        {
            // Arrange
            var cyclic = new CyclicContent();
            cyclic.Self = cyclic;
            var document = new ExportDocument
            {
                Conditions = [],
                Rulesets =
                [
                    new ExportRuleset
                    {
                        Name = "Discounts",
                        Rules =
                        [
                            new ExportRule { Name = "Good", Content = "text" },
                            new ExportRule { Name = "Cyclic", Content = cyclic },
                            new ExportRule { Name = "Throwing", Content = new ThrowingContent() },
                        ],
                    },
                ],
            };

            // Act
            var result = ExportDocumentSerializer.Serialize(document);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Json.Should().BeNull();
            result.Errors.Should().HaveCount(2);
            result.Errors[0].Should().Contain("rule 'Cyclic' of ruleset 'Discounts'");
            result.Errors[1].Should().Contain("rule 'Throwing' of ruleset 'Discounts'").And.Contain("not available");
        }

        private sealed class CyclicContent
        {
            public CyclicContent Self { get; set; }
        }

        private sealed class ThrowingContent
        {
            public string Value => throw new InvalidOperationException("not available");
        }
    }
}
