using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading;

/// <summary>
/// One dated row of the work log's features, fixes or cleanups: its id, the day it landed and its words. It knows the
/// short headline a visitor reads, so the page shows "Flat has no depth" and not the whole row.
/// </summary>
/// <remarks>
/// It reads a row with plain string methods: a table row is cells between pipes, so splitting on them says all a
/// pattern would, and a reader can follow it without decoding one.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
internal sealed record WorkLogRow(string Id, DateOnly Day, string What)
{
    /// <summary>The most a headline holds, so it fits on a tile's title.</summary>
    public const int HeadlineLimit = 60;

    /// <summary>How a table row starts and ends, and what stands between its cells.</summary>
    private const string RowStart = "| ";

    private const string RowEnd = " |";
    private const string CellBreak = " | ";

    /// <summary>A dated row has three cells: its id, its day and its words.</summary>
    private const int Cells = 3;

    /// <summary>How the work log writes a day.</summary>
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>What a fix's id starts with.</summary>
    private const string FixKind = "FX";

    /// <summary>What a closed parent's row says after its headline.</summary>
    private const string ClosedNote = "closed";

    /// <summary>What stands between a headline and a note about it, and between the clauses of a headline.</summary>
    private const string ClauseBreak = ", ";

    /// <summary>The three kinds of item, the longest first, so a fix isn't read as a feature.</summary>
    private static readonly string[] Kinds = [FixKind, "CL", "F"];

    /// <summary>Where a row's headline ends at the latest: its first colon or semicolon.</summary>
    private static readonly char[] HeadlineEnds = [':', ';'];

    /// <summary>A fix is only counted on the page, never listed.</summary>
    public bool IsFix => Id.StartsWith(FixKind, StringComparison.Ordinal);

    /// <summary>The row as the page lists it: its id and its headline.</summary>
    public ShippedItem Shipped => new(Id, Headline);

    /// <summary>
    /// The row's words before its colon, without the note that says whose child it is or that it closed, and never
    /// longer than a tile's title holds.
    /// </summary>
    public string Headline => Shortened(WithoutNote(FirstPart(What)));

    /// <summary>
    /// Reads one line of the work log as a dated row. A header, a separator, an open row with no day, or a line
    /// outside a table isn't one.
    /// </summary>
    public static bool TryParse(string line, [NotNullWhen(true)] out WorkLogRow? row)
    {
        row = null;
        string text = line.TrimEnd('\r');
        if (text.Length < RowStart.Length + RowEnd.Length) return false;
        if (!text.StartsWith(RowStart, StringComparison.Ordinal)) return false;
        if (!text.EndsWith(RowEnd, StringComparison.Ordinal)) return false;

        // The words come last and keep any pipe of their own, so the split stops at three cells.
        string[] cells = text[RowStart.Length..^RowEnd.Length].Split(CellBreak, Cells);
        if (cells.Length != Cells) return false;
        if (IdLength(cells[0]) != cells[0].Length) return false;
        if (!DateOnly.TryParseExact(cells[1], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var day)) return false;

        row = new WorkLogRow(cells[0], day, cells[2].Trim());
        return true;
    }

    /// <summary>The words up to the row's first colon, where its details start.</summary>
    private static string FirstPart(string what)
    {
        int end = what.IndexOfAny(HeadlineEnds);
        return end < 0 ? what : what[..end];
    }

    /// <summary>
    /// Cuts the headline at the first comma whose clause is a note about the item, such as "F169's fourth child" or
    /// "closed", so a comma that belongs to the headline, as in "The card, the brand and the close", stays.
    /// </summary>
    private static string WithoutNote(string words)
    {
        string[] clauses = words.Split(ClauseBreak);
        int note = Array.FindIndex(clauses, 1, IsNote);
        return note < 0 ? words : string.Join(ClauseBreak, clauses[..note]);
    }

    /// <summary>A clause is a note when it says the item closed, or names another item.</summary>
    private static bool IsNote(string clause) =>
        clause == ClosedNote || clause.Split(' ').Any(word => IdLength(word) > 0);

    /// <summary>A headline too long for a tile ends at the last whole word that fits.</summary>
    private static string Shortened(string words)
    {
        string trimmed = words.Trim();
        if (trimmed.Length <= HeadlineLimit) return trimmed;

        int lastSpace = trimmed.LastIndexOf(' ', HeadlineLimit);
        string cut = lastSpace > 0 ? trimmed[..lastSpace] : trimmed[..HeadlineLimit];
        return cut.TrimEnd(',', ' ');
    }

    /// <summary>
    /// How much of the start of the text is an item's id, such as F169.4, CL68 or FX220, and 0 when it doesn't start
    /// with one.
    /// </summary>
    private static int IdLength(string text)
    {
        string? kind = Kinds.FirstOrDefault(kind => text.Length > kind.Length &&
                                                    text.StartsWith(kind, StringComparison.Ordinal) &&
                                                    char.IsAsciiDigit(text[kind.Length]));
        if (kind is null) return 0;

        // Its number runs on through the dots of its children, F126.5.1.
        int end = kind.Length;
        while (end < text.Length && (char.IsAsciiDigit(text[end]) || text[end] == '.')) end++;
        return end;
    }
}
