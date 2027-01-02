namespace Regulae.WebUI.Editing
{
    using System.Globalization;

    /// <summary>
    /// Reads numbers the same way for every user, whatever the culture of the server.
    /// </summary>
    internal static class ValueParser
    {
        public const string NotDecimalMessage = "is not a number. Use a dot for decimals.";
        public const string NotIntegerMessage = "is not a whole number.";

        // Does not allow thousands separators, which would read "1,5" as 15.
        private const NumberStyles DecimalStyle = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint
            | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

        public static bool TryParseDecimal(string text, out decimal value)
            => decimal.TryParse(text, DecimalStyle, CultureInfo.InvariantCulture, out value);

        public static bool TryParseInteger(string text, out int value)
            => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
