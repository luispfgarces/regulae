namespace Regulae.Providers.MongoDb.Tests.Serialization
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using FluentAssertions;
    using MongoDB.Bson;
    using MongoDB.Bson.IO;
    using MongoDB.Bson.Serialization;
    using Regulae.Providers.MongoDb.Serialization;
    using Xunit;

    public class RuleContentBsonSerializerTests
    {
        private static readonly Guid SampleGuid = Guid.Parse("c5dc50db-37b8-4aa6-9002-2a359b08381b");

        [Fact]
        public void Ctor_GivenUnspecifiedGuidRepresentation_ThrowsArgumentException()
        {
            // Act
            var act = () => new RuleContentBsonSerializer(GuidRepresentation.Unspecified);

            // Assert
            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("guidRepresentation");
        }

        [Fact]
        public void Deserialize_GivenLegacyGuidsWrittenByPreviousProviderVersion_ReadsGuids()
        {
            // Arrange
            var serializer = new RuleContentBsonSerializer(GuidRepresentation.CSharpLegacy);
            var document = new BsonDocument("Content", new BsonDocument
            {
                { "G", new BsonBinaryData(SampleGuid, GuidRepresentation.CSharpLegacy) },
                {
                    "Arr", new BsonDocument
                    {
                        { "_t", "System.Object[]" },
                        { "_v", new BsonArray { new BsonBinaryData(SampleGuid, GuidRepresentation.CSharpLegacy) } },
                    }
                },
            });

            // Act
            var actual = (IDictionary<string, object>)Deserialize(serializer, document);

            // Assert
            actual["G"].Should().Be(SampleGuid);
            actual["Arr"].Should().BeOfType<object[]>().Which.Should().ContainSingle().Which.Should().Be(SampleGuid);
        }

        [Theory]
        [InlineData(GuidRepresentation.CSharpLegacy, BsonBinarySubType.UuidLegacy)]
        [InlineData(GuidRepresentation.Standard, BsonBinarySubType.UuidStandard)]
        public void Serialize_GivenContentWithGuidsAtAnyDepth_WritesAndReadsWithConfiguredRepresentation(
            GuidRepresentation guidRepresentation,
            BsonBinarySubType expectedSubType)
        {
            // Arrange
            var serializer = new RuleContentBsonSerializer(guidRepresentation);
            dynamic inner = new ExpandoObject();
            inner.Id = SampleGuid;
            dynamic content = new ExpandoObject();
            content.Id = SampleGuid;
            content.Name = "Sample";
            content.Count = 3;
            content.Inner = inner;
            content.Ids = new object[] { SampleGuid, "x" };
            content.Nothing = null;

            // Act
            var document = Serialize(serializer, (object)content);
            var actual = (IDictionary<string, object>)Deserialize(serializer, document);

            // Assert
            var serializedContent = document["Content"].AsBsonDocument;
            serializedContent["Id"].AsBsonBinaryData.SubType.Should().Be(expectedSubType);
            serializedContent["Inner"]["Id"].AsBsonBinaryData.SubType.Should().Be(expectedSubType);
            serializedContent["Ids"][0].AsBsonBinaryData.SubType.Should().Be(expectedSubType);

            actual["Id"].Should().Be(SampleGuid);
            actual["Name"].Should().Be("Sample");
            actual["Count"].Should().Be(3);
            ((IDictionary<string, object>)actual["Inner"])["Id"].Should().Be(SampleGuid);
            actual["Ids"].Should().BeEquivalentTo(new object[] { SampleGuid, "x" });
            actual["Nothing"].Should().BeNull();
        }

        [Theory]
        [InlineData("plain text")]
        [InlineData(10)]
        [InlineData(true)]
        public void Serialize_GivenScalarContent_RoundTripsValue(object content)
        {
            // Arrange
            var serializer = new RuleContentBsonSerializer(GuidRepresentation.CSharpLegacy);

            // Act
            var actual = Deserialize(serializer, Serialize(serializer, content));

            // Assert
            actual.Should().Be(content);
        }

        [Fact]
        public void Serialize_GivenGuidContent_RoundTripsWithoutGlobalGuidSerializerConfigured()
        {
            // Arrange
            var serializer = new RuleContentBsonSerializer(GuidRepresentation.CSharpLegacy);

            // Act
            var actual = Deserialize(serializer, Serialize(serializer, SampleGuid));

            // Assert
            actual.Should().Be(SampleGuid);
        }

        private static object Deserialize(RuleContentBsonSerializer serializer, BsonDocument document)
        {
            using var reader = new BsonDocumentReader(document);
            reader.ReadStartDocument();
            reader.ReadName();
            return serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader));
        }

        private static BsonDocument Serialize(RuleContentBsonSerializer serializer, object content)
        {
            var document = new BsonDocument();
            using var writer = new BsonDocumentWriter(document);
            writer.WriteStartDocument();
            writer.WriteName("Content");
            serializer.Serialize(BsonSerializationContext.CreateRoot(writer), content);
            writer.WriteEndDocument();
            return document;
        }
    }
}
