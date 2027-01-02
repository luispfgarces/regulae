namespace Regulae
{
    using System;
    using System.Dynamic;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    internal sealed class ObjectContentContainer : IContentContainer
    {
        private static readonly JsonSerializerOptions conversionOptions = new()
        {
            Converters = { new JsonStringEnumConverter() },
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        private readonly object content;

        public ObjectContentContainer(object content)
        {
            this.content = content;
        }

        public TContent GetContentAs<TContent>()
        {
            if (this.content is ExpandoObject and not TContent)
            {
                return this.ConvertContentTo<TContent>();
            }

            try
            {
                return (TContent)this.content;
            }
            catch (InvalidCastException ice)
            {
                throw new ContentTypeException($"Cannot cast content to provided type as {nameof(TContent)}: {typeof(TContent).FullName}", ice);
            }
        }

        private TContent ConvertContentTo<TContent>()
        {
            try
            {
                // Content created without knowing its class, e.g. on the Web UI.
                var json = JsonSerializer.SerializeToUtf8Bytes(this.content, conversionOptions);
                return JsonSerializer.Deserialize<TContent>(json, conversionOptions)!;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
            {
                throw new ContentTypeException($"Cannot convert content to provided type as {nameof(TContent)}: {typeof(TContent).FullName}", ex);
            }
        }
    }
}