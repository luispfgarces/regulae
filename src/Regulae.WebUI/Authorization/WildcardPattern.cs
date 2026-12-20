namespace Regulae.WebUI.Authorization
{
    using System;

    /// <summary>
    /// Matches names against patterns where <c>*</c> stands for any sequence of characters.
    /// Comparison is ordinal (case-sensitive), like ruleset names in the rules engine.
    /// </summary>
    internal static class WildcardPattern
    {
        public static bool IsMatch(string pattern, string value)
        {
            if (pattern is null || value is null)
            {
                return false;
            }

            return IsMatch(pattern.AsSpan(), value.AsSpan());
        }

        private static bool IsMatch(ReadOnlySpan<char> pattern, ReadOnlySpan<char> value)
        {
            // Iterative glob match with backtracking to the last '*'.
            int p = 0, v = 0, starP = -1, starV = 0;
            while (v < value.Length)
            {
                if (p < pattern.Length && pattern[p] == '*')
                {
                    starP = p++;
                    starV = v;
                }
                else if (p < pattern.Length && pattern[p] == value[v])
                {
                    p++;
                    v++;
                }
                else if (starP >= 0)
                {
                    p = starP + 1;
                    v = ++starV;
                }
                else
                {
                    return false;
                }
            }

            while (p < pattern.Length && pattern[p] == '*')
            {
                p++;
            }

            return p == pattern.Length;
        }
    }
}
