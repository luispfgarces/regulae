namespace Regulae.Providers.SqlServer.Serialization
{
    using System;
    using System.Buffers;
    using System.Collections;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Regulae.ConditionNodes;

    /// <summary>
    /// Serializes the conditions tree of a rule to JSON.
    /// </summary>
    internal static class ConditionNodeJsonSerializer
    {
        // SQL Server reads JSON up to 128 levels. A group of conditions uses two, one for itself
        // and another for its children, and a condition with a list uses the last two.
        private const int MaxGroupsDepth = 63;
        private const int MaxJsonDepth = 128;

        private static readonly JsonDocumentOptions DocumentOptions = new() { MaxDepth = MaxJsonDepth };

        private static readonly JsonWriterOptions WriterOptions = new()
        {
            Encoder = JsonValues.SerializerOptions.Encoder,
            MaxDepth = MaxJsonDepth,
        };

        public static IConditionNode Deserialize(string json)
        {
            using var document = JsonDocument.Parse(json, DocumentOptions);
            return ReadNode(document.RootElement);
        }

        public static string Serialize(IConditionNode conditionNode)
        {
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            {
                WriteNode(writer, conditionNode, groupsDepth: 0);
            }

            return Encoding.UTF8.GetString(buffer.WrittenSpan);
        }

        private static T ReadEnum<T>(JsonElement element, string propertyName)
            where T : struct, Enum
            => Enum.Parse<T>(element.GetProperty(propertyName).GetString()!);

        private static IConditionNode ReadNode(JsonElement element)
        {
            var logicalOperator = ReadEnum<LogicalOperators>(element, "op");
            IConditionNode conditionNode = logicalOperator == LogicalOperators.Eval
                ? new ValueConditionNode(
                    element.GetProperty("condition").GetString()!,
                    ReadEnum<Operators>(element, "operator"),
                    ReadOperand(element))
                : new ComposedConditionNode(logicalOperator, element.GetProperty("children").EnumerateArray().Select(ReadNode).ToArray());

            if (element.TryGetProperty("properties", out var properties))
            {
                foreach (var property in properties.EnumerateObject())
                {
                    conditionNode.Properties[property.Name] = JsonValues.ToObject(property.Value)!;
                }
            }

            return conditionNode;
        }

        private static Operand ReadOperand(JsonElement element)
        {
            var dataType = ReadEnum<DataTypes>(element, "dataType");
            var cardinality = ReadEnum<Cardinalities>(element, "cardinality");
            var value = element.GetProperty("value");

            if (value.ValueKind == JsonValueKind.Null)
            {
                return new Operand(null, dataType, cardinality);
            }

            object operandValue = dataType switch
            {
                DataTypes.Integer => ReadValue(v => v.GetInt32()),
                DataTypes.Decimal => ReadValue(v => decimal.Parse(v.GetString()!, CultureInfo.InvariantCulture)),
                DataTypes.String => ReadValue(v => v.GetString()!),
                DataTypes.Boolean => ReadValue(v => v.GetBoolean()),
                _ => throw new NotSupportedException($"Unsupported data type: {dataType}."),
            };

            return new Operand(operandValue, dataType, cardinality);

            object ReadValue<T>(Func<JsonElement, T> read)
                where T : notnull
                => cardinality == Cardinalities.Many ? value.EnumerateArray().Select(read).ToArray() : read(value);
        }

        private static void WriteNode(Utf8JsonWriter writer, IConditionNode conditionNode, int groupsDepth)
        {
            writer.WriteStartObject();
            writer.WriteString("op", conditionNode.LogicalOperator.ToString());

            if (conditionNode is ComposedConditionNode composedConditionNode)
            {
                if (groupsDepth == MaxGroupsDepth)
                {
                    throw new InvalidOperationException(
                        $"The conditions of the rule are nested more than {MaxGroupsDepth} levels, which SQL Server does not support.");
                }

                writer.WriteStartArray("children");
                foreach (var childConditionNode in composedConditionNode.ChildConditionNodes)
                {
                    WriteNode(writer, childConditionNode, groupsDepth + 1);
                }

                writer.WriteEndArray();
            }
            else
            {
                var valueConditionNode = (ValueConditionNode)conditionNode;
                writer.WriteString("condition", valueConditionNode.Condition);
                writer.WriteString("operator", valueConditionNode.Operator.ToString());
                WriteOperand(writer, valueConditionNode.RightOperand);
            }

            if (conditionNode.Properties.Count > 0)
            {
                writer.WritePropertyName("properties");
                JsonSerializer.Serialize(writer, conditionNode.Properties, JsonValues.SerializerOptions);
            }

            writer.WriteEndObject();
        }

        private static void WriteOperand(Utf8JsonWriter writer, Operand operand)
        {
            writer.WriteString("dataType", operand.DataType.ToString());
            writer.WriteString("cardinality", operand.Cardinality.ToString());
            writer.WritePropertyName("value");

            if (operand.Cardinality == Cardinalities.Many && operand.Value is IEnumerable values)
            {
                writer.WriteStartArray();
                foreach (var value in values)
                {
                    WriteValue(writer, value, operand.DataType);
                }

                writer.WriteEndArray();
            }
            else
            {
                WriteValue(writer, operand.Value, operand.DataType);
            }
        }

        private static void WriteValue(Utf8JsonWriter writer, object? value, DataTypes dataType)
        {
            if (value is null)
            {
                writer.WriteNullValue();
                return;
            }

            switch (dataType)
            {
                case DataTypes.Integer:
                    writer.WriteNumberValue(Convert.ToInt32(value, CultureInfo.InvariantCulture));
                    break;

                case DataTypes.Decimal:
                    // As text, no tool that reads the JSON can round it.
                    writer.WriteStringValue(Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                    break;

                case DataTypes.String:
                    writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture));
                    break;

                case DataTypes.Boolean:
                    writer.WriteBooleanValue(Convert.ToBoolean(value, CultureInfo.InvariantCulture));
                    break;

                default:
                    throw new NotSupportedException($"Unsupported data type: {dataType}.");
            }
        }
    }
}
