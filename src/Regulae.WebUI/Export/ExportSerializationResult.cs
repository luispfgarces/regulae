namespace Regulae.WebUI.Export
{
    using System.Collections.Generic;

    /// <summary>
    /// The JSON of an exported file, or the reasons why it could not be written.
    /// </summary>
    internal sealed class ExportSerializationResult
    {
        private ExportSerializationResult(string json, IReadOnlyList<string> errors)
        {
            this.Json = json;
            this.Errors = errors;
        }

        public IReadOnlyList<string> Errors { get; }

        public bool IsSuccess => this.Errors.Count == 0;

        public string Json { get; }

        public static ExportSerializationResult Failure(IReadOnlyList<string> errors) => new ExportSerializationResult(json: null, errors);

        public static ExportSerializationResult Success(string json) => new ExportSerializationResult(json, []);
    }
}
