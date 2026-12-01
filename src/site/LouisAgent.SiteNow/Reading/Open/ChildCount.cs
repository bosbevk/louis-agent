using System.Globalization;

namespace LouisAgent.SiteNow.Reading.Open;

/// <summary>
/// Reads how many children an open row says its work has, in its own words: "seven children", or "12 children". A row
/// that names its children without saying how many says no count, since its list may not be whole.
/// </summary>
/// <remarks>
/// It reads the words with plain string methods: it splits them into words and looks at the one right before
/// "children", a number word or digits, so a reader can follow it without decoding a pattern.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class ChildCount
{
    /// <summary>The word a count stands right before.</summary>
    private const string Children = "children";

    /// <summary>What stands between two words in a row's text, a sentence's full stop among them.</summary>
    private static readonly char[] WordBreaks = [' ', ',', ';', ':', '.', '(', ')'];

    /// <summary>The numbers a row writes in words, as "seven children".</summary>
    private static readonly Dictionary<string, int> NumberWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["two"] = 2,
        ["three"] = 3,
        ["four"] = 4,
        ["five"] = 5,
        ["six"] = 6,
        ["seven"] = 7,
        ["eight"] = 8,
        ["nine"] = 9,
        ["ten"] = 10,
        ["eleven"] = 11,
        ["twelve"] = 12
    };

    /// <summary>The count the words give right before "children", the first time they give one.</summary>
    public static bool TryRead(string words, out int count)
    {
        count = 0;
        string[] split = words.Split(WordBreaks, StringSplitOptions.RemoveEmptyEntries);
        for (int at = 1; at < split.Length; at++)
        {
            if (!split[at].Equals(Children, StringComparison.OrdinalIgnoreCase)) continue;
            if (TryNumber(split[at - 1], out count)) return true;
        }

        return false;
    }

    /// <summary>A word as a number: a number word, or digits.</summary>
    private static bool TryNumber(string word, out int number) =>
        NumberWords.TryGetValue(word, out number) ||
        int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
