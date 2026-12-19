namespace Regulae.Providers.MongoDb.Serialization
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Dynamic;
    using MongoDB.Bson;
    using MongoDB.Bson.IO;
    using MongoDB.Bson.Serialization;
    using MongoDB.Bson.Serialization.Serializers;

    /// <summary>
    /// BSON serializer for rules content that writes and reads <see cref="Guid"/> values (at any
    /// depth) using the configured <see cref="GuidRepresentation"/>, without depending on the
    /// application-wide Guid serialization settings of the MongoDB driver.
    /// </summary>
    internal sealed class RuleContentBsonSerializer : SerializerBase<object>
    {
        private const string DiscriminatorElementName = "_t";
        private const string ValueElementName = "_v";

        private readonly GuidRepresentation guidRepresentation;
        private readonly ObjectSerializer objectSerializer;

        public RuleContentBsonSerializer(GuidRepresentation guidRepresentation)
        {
            if (guidRepresentation == GuidRepresentation.Unspecified)
            {
                throw new ArgumentException("A Guid representation must be specified.", nameof(guidRepresentation));
            }

            this.guidRepresentation = guidRepresentation;
            this.objectSerializer = new ObjectSerializer(
                BsonSerializer.LookupDiscriminatorConvention(typeof(object)),
                guidRepresentation,
                ObjectSerializer.DefaultAllowedTypes);
        }

        public override object Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
        {
            var bsonValue = BsonValueSerializer.Instance.Deserialize(context);
            return this.ConvertFromBson(bsonValue);
        }

        public override bool Equals(object obj)
            => obj is RuleContentBsonSerializer other && this.guidRepresentation == other.guidRepresentation;

        public override int GetHashCode() => this.guidRepresentation.GetHashCode();

        public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, object value)
        {
            var writer = context.Writer;
            switch (value)
            {
                case null:
                    writer.WriteNull();
                    break;

                case Guid guid:
                    writer.WriteBinaryData(new BsonBinaryData(guid, this.guidRepresentation));
                    break;

                case IDictionary<string, object> dictionary:
                    writer.WriteStartDocument();
                    foreach (var keyValuePair in dictionary)
                    {
                        writer.WriteName(keyValuePair.Key);
                        this.Serialize(context, args, keyValuePair.Value);
                    }

                    writer.WriteEndDocument();
                    break;

                case IEnumerable enumerable when value is not string:
                    writer.WriteStartArray();
                    foreach (var item in enumerable)
                    {
                        this.Serialize(context, args, item);
                    }

                    writer.WriteEndArray();
                    break;

                default:
                    this.objectSerializer.Serialize(context, args, value);
                    break;
            }
        }

        private object ConvertFromBson(BsonValue bsonValue)
        {
            switch (bsonValue.BsonType)
            {
                case BsonType.Null:
                    return null;

                case BsonType.Binary when bsonValue.AsBsonBinaryData.SubType == BsonBinarySubType.UuidLegacy:
                    return bsonValue.AsBsonBinaryData.ToGuid(this.guidRepresentation);

                case BsonType.Binary when bsonValue.AsBsonBinaryData.SubType == BsonBinarySubType.UuidStandard:
                    return bsonValue.AsBsonBinaryData.ToGuid(GuidRepresentation.Standard);

                case BsonType.Array:
                    return this.ConvertArray(bsonValue.AsBsonArray);

                case BsonType.Document:
                    return this.ConvertDocument(bsonValue.AsBsonDocument);

                default:
                    return this.DeserializeWithObjectSerializer(bsonValue);
            }
        }

        private List<object> ConvertArray(BsonArray bsonArray)
        {
            var list = new List<object>(bsonArray.Count);
            foreach (var item in bsonArray)
            {
                list.Add(this.ConvertFromBson(item));
            }

            return list;
        }

        private object ConvertDocument(BsonDocument bsonDocument)
        {
            // Values whose type could not be inferred from BSON alone are written by the driver
            // as a discriminated value: { _t: "<type>", _v: <value> }.
            if (bsonDocument.ElementCount == 2
                && bsonDocument.TryGetValue(DiscriminatorElementName, out var discriminator)
                && bsonDocument.TryGetValue(ValueElementName, out var discriminatedValue))
            {
                if (discriminatedValue.IsBsonArray)
                {
                    var items = this.ConvertArray(discriminatedValue.AsBsonArray);
                    return discriminator.IsString && discriminator.AsString.EndsWith("[]", StringComparison.Ordinal)
                        ? items.ToArray()
                        : items;
                }

                return this.DeserializeWithObjectSerializer(bsonDocument);
            }

            IDictionary<string, object> expandoObject = new ExpandoObject();
            foreach (var element in bsonDocument)
            {
                expandoObject[element.Name] = this.ConvertFromBson(element.Value);
            }

            return expandoObject;
        }

        private object DeserializeWithObjectSerializer(BsonValue bsonValue)
        {
            var wrapper = new BsonDocument(ValueElementName, bsonValue);
            using var reader = new BsonDocumentReader(wrapper);
            reader.ReadStartDocument();
            reader.ReadName();
            var context = BsonDeserializationContext.CreateRoot(reader);
            return this.objectSerializer.Deserialize(context);
        }
    }
}
