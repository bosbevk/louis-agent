using System.Diagnostics.CodeAnalysis;

namespace LouisAgent.SiteNow.Reading;

/// <summary>One row of a Markdown table, as the TODO and the work log write it: its cells between the pipes.</summary>
/// <remarks>
/// It reads a row with plain string methods: a table row is cells between pipes, so splitting on them says all a
/// pattern would, and a reader can follow it without decoding one.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
internal sealed record TableRow(IReadOnlyList<string> Cells)
{
    /// <summary>How a table row starts and ends, and what stands between its cells.</summary>
    private const string RowStart = "| ";

    private const string RowEnd = " |";
    private const string CellBreak = " | ";

    /// <summary>
    /// Reads one line as a row of so many cells. A separator, a line outside a table or a row of another width isn't
    /// one. The last cell keeps any pipe of its own, so the split stops at the count.
    /// </summary>
    public static bool TryParse(string line, int cells, [NotNullWhen(true)] out TableRow? row)
    {
        row = null;
        string text = line.TrimEnd('\r');
        if (text.Length < RowStart.Length + RowEnd.Length) return false;
        if (!text.StartsWith(RowStart, StringComparison.Ordinal)) return false;
        if (!text.EndsWith(RowEnd, StringComparison.Ordinal)) return false;

        string[] parts = text[RowStart.Length..^RowEnd.Length].Split(CellBreak, cells);
        if (parts.Length != cells) return false;

        row = new TableRow(parts);
        return true;
    }
}
