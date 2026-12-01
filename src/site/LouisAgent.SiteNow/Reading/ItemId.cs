using System.Diagnostics.CodeAnalysis;

namespace LouisAgent.SiteNow.Reading;

/// <summary>
/// An item's id as the TODO, the work log and a commit's scope write it: a feature F169, its child F169.4, a cleanup
/// CL68 or a fix FX220. It knows which ids are its own parts, so F169.7 belongs to F169 and F16 has nothing to do
/// with F169.
/// </summary>
/// <remarks>
/// A value object: every reader asks it what an id is and whose part it is, so that rule is written once, and a
/// reader never compares the text of two ids itself.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
public sealed record ItemId(string Text)
{
    /// <summary>What a fix's id starts with.</summary>
    private const string FixKind = "FX";

    /// <summary>What stands between an item's number and its part's, F169.7.</summary>
    private const char PartMark = '.';

    /// <summary>The three kinds of item, the longest first, so a fix isn't read as a feature.</summary>
    private static readonly string[] Kinds = [FixKind, "CL", "F"];

    /// <summary>A fix is only counted on the page, never listed.</summary>
    public bool IsFix => Text.StartsWith(FixKind, StringComparison.Ordinal);

    /// <summary>One of this item's parts, at any depth: F169.7 and F169.7.1 are, F169 and F1690 aren't.</summary>
    public bool HasPart(ItemId other) => other.Text.StartsWith($"{Text}{PartMark}", StringComparison.Ordinal);

    /// <summary>One of this item's own children, one level down: F169.7 is, F169.7.1 and F1690 aren't.</summary>
    public bool HasChild(ItemId other) => HasPart(other) && !other.Text[(Text.Length + 1)..].Contains(PartMark);

    /// <summary>This item itself, or one of its parts.</summary>
    public bool Holds(ItemId other) => other == this || HasPart(other);

    /// <summary>The id as it is written.</summary>
    public override string ToString() => Text;

    /// <summary>Reads the whole text as an id: F169.7 is one, "F169.7's" and "roadmap" aren't.</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out ItemId? id)
    {
        id = text.Length > 0 && LengthAtStart(text) == text.Length ? new ItemId(text) : null;
        return id is not null;
    }

    /// <summary>Every id the text names, each once, in the order it first names them.</summary>
    public static IReadOnlyList<ItemId> AllIn(string text) =>
    [
        .. Enumerable.Range(0, text.Length)
            // An id starts a word, so the F in "FFF1" or the 1 in "CL1" isn't read as another id's start.
            .Where(start => start == 0 || !char.IsAsciiLetterOrDigit(text[start - 1]))
            .Select(start => text.Substring(start, LengthAtStart(text.AsSpan(start))))
            .Where(id => id.Length > 0)
            .Distinct()
            .Select(id => new ItemId(id))
    ];

    /// <summary>
    /// How much of the start of the text is an item's id, such as F169.4, CL68 or FX220, and 0 when it doesn't start
    /// with one. A full stop after it ends a sentence, not its number.
    /// </summary>
    public static int LengthAtStart(ReadOnlySpan<char> text)
    {
        int kind = KindLength(text);
        if (kind == 0) return 0;

        // Its number runs on through the dots of its parts, F126.5.1, while a digit follows each dot.
        int end = kind;
        while (end < text.Length && (char.IsAsciiDigit(text[end]) || IsPartMarkBeforeDigit(text, end))) end++;
        return end;
    }

    /// <summary>How long the kind is that the text starts with, F, CL or FX, when a number follows it.</summary>
    private static int KindLength(ReadOnlySpan<char> text)
    {
        foreach (string kind in Kinds)
        {
            if (text.Length > kind.Length && text.StartsWith(kind) && char.IsAsciiDigit(text[kind.Length]))
                return kind.Length;
        }

        return 0;
    }

    /// <summary>A dot that leads into a part's number, as in F169.7, rather than one that ends a sentence.</summary>
    private static bool IsPartMarkBeforeDigit(ReadOnlySpan<char> text, int at) =>
        text[at] == PartMark && at + 1 < text.Length && char.IsAsciiDigit(text[at + 1]);
}
