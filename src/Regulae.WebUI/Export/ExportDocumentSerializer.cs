namespace Regulae.WebUI.Export
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Regulae.WebUI.Utilities;

    internal static class ExportDocumentSerializer
    {
        private static readonly JsonSerializerOptions jsonSerializerOptions = CreateJsonSerializerOptions();

        public static ExportSerializationResult Serialize(ExportDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);

            if (TrySerialize(document, out var json, out var error))
            {
                return ExportSerializationResult.Success(json);
            }

            // Rule contents are the only objects not defined here, so look for the ones that fail.
            var errors = new List<string>();
            foreach (var ruleset in document.Rulesets)
            {
                foreach (var rule in ruleset.Rules)
                {
                    if (!TrySerialize(rule, out _, out var ruleError))
                    {
                        errors.Add($"The content of rule '{rule.Name}' of ruleset '{ruleset.Name}' cannot be written as JSON: {ruleError}");
                    }
                }
            }

            return ExportSerializationResult.Failure(errors.Count > 0 ? errors : [error]);
        }

        private static JsonSerializerOptions CreateJsonSerializerOptions()
        {
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                IncludeFields = true,
                WriteIndented = true,
            };
            options.Converters.Add(new JsonStringEnumConverter());
            options.Converters.Add(new PolymorphicWriteOnlyJsonConverter<ExportConditionNode>());
            return options;
        }

        private static bool TrySerialize<T>(T value, out string json, out string error)
        {
            try
            {
                json = JsonSerializer.Serialize(value, jsonSerializerOptions);
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                // Contents are objects of the application, so reading their properties can throw anything.
                json = null;
                error = exception.Message;
                return false;
            }
        }
    }
}
