namespace Regulae.Providers.SqlServer.Serialization
{
    using System.Collections.Generic;
    using System.Dynamic;
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    internal static class JsonValues
    {
        // The JSON is never part of a web page, so text is kept readable in the database.
        public static readonly JsonSerializerOptions SerializerOptions = new()
        {
            Converters = { new JsonStringEnumConverter() },
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };

        /// <summary>
        /// Converts JSON to the closest .NET value, for when the type is not known.
        /// </summary>
        public static object? ToObject(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    return element.GetString();

                case JsonValueKind.Number:
                    return ToNumber(element);

                case JsonValueKind.True:
                    return true;

                case JsonValueKind.False:
                    return false;

                case JsonValueKind.Array:
                    return element.EnumerateArray().Select(ToObject).ToList();

                case JsonValueKind.Object:
                    IDictionary<string, object?> expandoObject = new ExpandoObject();
                    foreach (var property in element.EnumerateObject())
                    {
                        expandoObject[property.Name] = ToObject(property.Value);
                    }

                    return expandoObject;

                default:
                    return null;
            }
        }

        private static object ToNumber(JsonElement element)
        {
            if (element.TryGetInt32(out var intValue))
            {
                return intValue;
            }

            if (element.TryGetInt64(out var longValue))
            {
                return longValue;
            }

            // Very small numbers become zero as decimals. They are written with an exponent.
            return !element.GetRawText().Contains('E', System.StringComparison.OrdinalIgnoreCase) && element.TryGetDecimal(out var decimalValue)
                ? decimalValue
                : element.GetDouble();
        }
    }
}
