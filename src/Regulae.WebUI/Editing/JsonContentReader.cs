namespace Regulae.WebUI.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Converts JSON entered by the user to the content of a rule.
    /// </summary>
    internal static class JsonContentReader
    {
        private static readonly JsonSerializerOptions serializerOptions = new()
        {
            Converters = { new JsonStringEnumConverter() },
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        /// <summary>
        /// Converts JSON to the given class or, when it is not known, to the closest .NET value.
        /// </summary>
        /// <exception cref="JsonException">The text is not valid JSON, or does not fit the class.</exception>
        public static object Read(string json, Type contentClass)
        {
            if (contentClass is not null)
            {
                return JsonSerializer.Deserialize(json, contentClass, serializerOptions);
            }

            using var document = JsonDocument.Parse(json);
            return ToObject(document.RootElement);
        }

        private static object ToNumber(JsonElement element)
        {
            if (element.TryGetInt32(out var integer))
            {
                return integer;
            }

            if (element.TryGetInt64(out var longInteger))
            {
                return longInteger;
            }

            return element.TryGetDecimal(out var number) ? number : element.GetDouble();
        }

        private static object ToObject(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    IDictionary<string, object> properties = new ExpandoObject();
                    foreach (var property in element.EnumerateObject())
                    {
                        properties[property.Name] = ToObject(property.Value);
                    }

                    return properties;

                case JsonValueKind.Array:
                    return element.EnumerateArray().Select(ToObject).ToList();

                case JsonValueKind.Number:
                    return ToNumber(element);

                case JsonValueKind.String:
                    return element.GetString();

                case JsonValueKind.True:
                case JsonValueKind.False:
                    return element.GetBoolean();

                default:
                    return null;
            }
        }
    }
}
