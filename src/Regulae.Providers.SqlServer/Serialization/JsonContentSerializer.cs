namespace Regulae.Providers.SqlServer.Serialization
{
    using System;
    using System.Dynamic;
    using System.Text.Json;
    using Regulae.Serialization;

    /// <summary>
    /// Serializes the content of rules to JSON. The .NET type is not saved, because the consumer
    /// gives it when reading the content.
    /// </summary>
    internal sealed class JsonContentSerializer : IContentSerializer, IContentSerializationProvider
    {
        public object Deserialize(object serializedContent, Type type)
        {
            var json = (string)serializedContent;
            if (type == typeof(object) || type == typeof(ExpandoObject))
            {
                using var document = JsonDocument.Parse(json);
                return JsonValues.ToObject(document.RootElement)!;
            }

            try
            {
                return JsonSerializer.Deserialize(json, type, JsonValues.SerializerOptions)!;
            }
            catch (JsonException exception)
            {
                throw new ContentTypeException($"Cannot read content as type: {type.FullName}", exception);
            }
        }

        public IContentSerializer GetContentSerializer(string ruleset) => this;

        public object Serialize(object content)
        {
            ArgumentNullException.ThrowIfNull(content);

            return JsonSerializer.Serialize(content, content.GetType(), JsonValues.SerializerOptions);
        }
    }
}
