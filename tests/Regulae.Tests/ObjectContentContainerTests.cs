namespace Regulae.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using FluentAssertions;
    using Regulae;
    using Xunit;

    public class ObjectContentContainerTests
    {
        private enum Color
        {
            Red = 0,
            Green = 1,
        }

        [Fact]
        public void GetContentAs_ExpandoObjectAsClass_ConvertsContent()
        {
            // Arrange
            dynamic supplier = new ExpandoObject();
            supplier.Name = "ACME";
            dynamic content = new ExpandoObject();
            content.Name = "Summer";
            content.Rate = 12.5m;
            content.Uses = 3L;
            content.Color = "Green";
            content.Since = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            content.Supplier = supplier;
            content.Tags = new List<object> { "a", "b" };
            var sut = new ObjectContentContainer(content);

            // Act
            var actual = sut.GetContentAs<Discount>();

            // Assert
            actual.Should().BeEquivalentTo(new Discount
            {
                Name = "Summer",
                Rate = 12.5m,
                Uses = 3,
                Color = Color.Green,
                Since = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                Supplier = new Supplier { Name = "ACME" },
                Tags = ["a", "b"],
            });
        }

        [Fact]
        public void GetContentAs_ExpandoObjectAsTypeItCanBeCastTo_ReturnsSameInstance()
        {
            // Arrange
            var content = new ExpandoObject();
            var sut = new ObjectContentContainer(content);

            // Act & Assert
            sut.GetContentAs<object>().Should().BeSameAs(content);
            sut.GetContentAs<ExpandoObject>().Should().BeSameAs(content);
            sut.GetContentAs<IDictionary<string, object>>().Should().BeSameAs(content);
        }

        [Fact]
        public void GetContentAs_ExpandoObjectThatDoesNotFitType_ThrowsContentTypeException()
        {
            // Arrange
            dynamic content = new ExpandoObject();
            content.Uses = "many";
            var sut = new ObjectContentContainer(content);

            // Act
            Action asClass = () => sut.GetContentAs<Discount>();
            Action asString = () => sut.GetContentAs<string>();

            // Assert
            asClass.Should().Throw<ContentTypeException>();
            asString.Should().Throw<ContentTypeException>();
        }

        [Fact]
        public void GetContentAs_ExpandoObjectWithPropertyMissingOnType_ThrowsContentTypeException()
        {
            // Arrange
            dynamic content = new ExpandoObject();
            content.Nmae = "Summer";
            var sut = new ObjectContentContainer(content);

            // Act
            Action act = () => sut.GetContentAs<Discount>();

            // Assert
            act.Should().Throw<ContentTypeException>();
        }

        [Fact]
        public void GetContentAs_OtherContentAsAnotherType_ThrowsContentTypeException()
        {
            // Arrange
            var sut = new ObjectContentContainer(new Supplier { Name = "ACME" });

            // Act
            Action act = () => sut.GetContentAs<Discount>();

            // Assert
            act.Should().Throw<ContentTypeException>().WithInnerException<InvalidCastException>();
        }

        private sealed class Discount
        {
            public Color Color { get; set; }

            public string Name { get; set; }

            public decimal Rate { get; set; }

            public DateTime Since { get; set; }

            public Supplier Supplier { get; set; }

            public List<string> Tags { get; set; }

            public int Uses { get; set; }
        }

        private sealed class Supplier
        {
            public string Name { get; set; }
        }
    }
}
