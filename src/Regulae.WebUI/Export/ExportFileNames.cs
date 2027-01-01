namespace Regulae.WebUI.Export
{
    using System;
    using System.Buffers;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    internal static class ExportFileNames
    {
        // The file is saved on the user's computer, so the characters not allowed on any system are replaced.
        private static readonly SearchValues<char> invalidCharacters = SearchValues.Create("<>:\"/\\|?*");

        public static string Create(string instanceName, IReadOnlyCollection<string> rulesets, DateTime date)
        {
            var name = rulesets.Count == 1 ? rulesets.Single() : instanceName;
            var validName = string.Concat(name.Select(c => char.IsControl(c) || invalidCharacters.Contains(c) ? '-' : c));
            return string.Create(CultureInfo.InvariantCulture, $"{validName}-{date:yyyy-MM-dd}");
        }
    }
}
