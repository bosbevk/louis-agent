using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Text;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.LastRow;

/// <summary>
/// The line a person is typing, after the words that ask for it, over as many rows as it needs. One taller than the
/// window shows the part around the cursor.
/// </summary>
/// <param name="prompt">The words that ask for it, with nothing in them hidden.</param>
/// <param name="style">What those words are written in; what the person types has no colour.</param>
/// <param name="text">What is typed so far.</param>
/// <param name="cursor">How many characters of the text stand before the cursor.</param>
internal sealed class TypedRows(string prompt, Style style, string text, int cursor) : ILastRow
{
    /// <summary>
    /// All of it stays, in one piece, so the terminal breaks it by itself and it can be copied as one line.
    /// </summary>
    public IReadOnlyList<(string Text, Style Style)> Stays => Slice((0, Line.Length)).ToArray();

    /// <summary>The whole line as it is shown, worked out once it is: of a long paste few lines ever are.</summary>
    private string Line => field ??= $"{prompt}{Escape(text)}";

    /// <inheritdoc/>
    public DrawnRows Draw(int width, int height)
    {
        var rows = CutRows(width);
        int at = prompt.Length + Escape(text[..cursor]).Length;
        int cursorRow = rows.FindLastIndex(row => row.Start <= at);

        // One row fewer than the window has, since a row that has scrolled away can't be taken off the screen.
        int most = Math.Max(height - 1, 1);
        int first = Math.Clamp(cursorRow - most / 2, 0, Math.Max(rows.Count - most, 0));
        (int Start, int End)[] shown = [.. rows.Skip(first).Take(most)];

        int above = cursorRow - first;
        bool isCursorAtEnd = at == shown[^1].End;
        var pieces = shown.SelectMany((row, index) => index is 0 ? Slice(row) : Slice(row).Prepend(NewRow));
        return new DrawnRows(pieces.ToArray())
        {
            RowsAbove = above,
            RowsBelow = shown.Length - 1 - above,
            BeforeCursor = isCursorAtEnd ? null : Slice((shown[above].Start, at)).ToArray()
        };
    }

    /// <summary>What starts the next row.</summary>
    private static (string Text, Style Style) NewRow => (Environment.NewLine, ScreenColours.Plain);

    /// <summary>
    /// What is typed as the screen shows it: a tab, and each character that would drive the terminal, as its code.
    /// </summary>
    private static string Escape(string typed) =>
        PlainTextWriter.EscapeToOneLine(typed).Replace("\t", VisibleText.EscapeCharacter('\t'));

    /// <summary>
    /// Where each row of the line starts and ends. The last cell of a row stays free, since a full row starts the next.
    /// </summary>
    private List<(int Start, int End)> CutRows(int width)
    {
        List<(int Start, int End)> rows = [];
        int start = 0;
        foreach (string row in CellRows.Cut(Line, Math.Max(width - 1, 1)))
        {
            rows.Add((start, start + row.Length));
            start += row.Length;
        }

        return rows;
    }

    /// <summary>
    /// A part of the line in its styles. It ends without a colour, also where nothing typed is in it.
    /// </summary>
    private IEnumerable<(string Text, Style Style)> Slice((int Start, int End) part)
    {
        int typedFrom = Math.Clamp(prompt.Length, part.Start, part.End);
        if (typedFrom > part.Start) yield return (Line[part.Start..typedFrom], style);
        yield return (Line[typedFrom..part.End], ScreenColours.Plain);
    }
}
