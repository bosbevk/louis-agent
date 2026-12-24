using System.Globalization;
using System.Text;

namespace LouisAgent.Abstractions.Messages;

/// <summary>
/// Text written so that nothing in it is hidden: a line break, and any character that doesn't show, becomes a code
/// such as <c>\n</c> or <c>\u202E</c>.
/// </summary>
public static class VisibleText
{
    /// <summary>
    /// The text in quotes, as JSON writes it. A quote or a backslash of its own is marked, so the text can't end early
    /// or pass for a code.
    /// </summary>
    public static string Quote(string text) =>
        $"\"{Escape(text.Replace(@"\", @"\\").Replace("\"", "\\\""))}\"";

    /// <summary>A tool's or an argument's name: bare when it is a plain one, else in quotes.</summary>
    public static string QuoteUnlessPlain(string name) => IsPlain(name) ? name : Quote(name);

    /// <summary>
    /// The text's lines, each with a code for every character in it that doesn't show. A line ends at a line feed; a
    /// carriage return alone doesn't end one, since a terminal would write over the line it stands in.
    /// </summary>
    public static IEnumerable<string> EscapeLines(string text) =>
        text.Replace("\r\n", "\n").Split('\n').Select(Escape);

    /// <summary>The text with a code for each character that doesn't show, and the rest as it is.</summary>
    public static string Escape(string text)
    {
        var written = new StringBuilder();
        for (var rest = text.AsSpan(); !rest.IsEmpty;)
        {
            // Half of a surrogate pair is read as the replacement character, which is written as a code too.
            Rune.DecodeFromUtf16(rest, out var rune, out int length);
            written.Append(EscapeIfHidden(rune, rest[..length]));
            rest = rest[length..];
        }

        return written.ToString();
    }

    /// <summary>The character, or half of a pair, as JSON's code for it.</summary>
    public static string EscapeCharacter(char unit) => unit switch
    {
        '\n' => @"\n",
        '\r' => @"\r",
        '\t' => @"\t",
        _ => string.Create(CultureInfo.InvariantCulture, $"\\u{(int)unit:X4}")
    };

    /// <summary>The name holds only letters, digits and joining marks, so it can't pass for anything else.</summary>
    private static bool IsPlain(string name) =>
        name.Length > 0 && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '_' or '-' or '.');

    /// <summary>One character: as it is when it shows, else its code, two codes when it takes a pair.</summary>
    private static string EscapeIfHidden(Rune rune, ReadOnlySpan<char> text) =>
        Shows(rune) ? text.ToString() : string.Concat(text.ToArray().Select(EscapeCharacter));

    /// <summary>The person can see the character, or it is a plain space.</summary>
    private static bool Shows(Rune rune) => Rune.GetUnicodeCategory(rune) switch
    {
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate => false,
        UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned => false,
        UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator => false,
        UnicodeCategory.SpaceSeparator => rune.Value == ' ',
        _ => !IsBlank(rune)
    };

    /// <summary>
    /// A letter, mark or symbol by its category that draws nothing: those Unicode lists as
    /// Default_Ignorable_Code_Point, the blank Braille pattern, and the replacement character, which stands for one
    /// that couldn't be read.
    /// </summary>
    private static bool IsBlank(Rune rune) => rune.Value is
        0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or (>= 0x180B and <= 0x180F) or 0x2800 or 0x3164
        or (>= 0xFE00 and <= 0xFE0F) or 0xFFA0 or 0xFFFD or (>= 0xE0100 and <= 0xE01EF);
}
