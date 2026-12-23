using System.Globalization;
using LouisAgent.Abstractions.Messages;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// A text that goes on in rows as wide as the space it is given, cut by the terminal's cells and not by its words, so
/// no space and no letter of it is lost. Give it one line, its hidden characters written as codes already.
/// </summary>
/// <param name="text">The line.</param>
/// <param name="style">What it is written in.</param>
internal sealed class CellRows(string text, Style style) : IRenderable
{
    /// <summary>
    /// What a row that a text goes on in starts with. No line of the chat's own begins this far in, which is how a
    /// person tells the two apart.
    /// </summary>
    private const string FurtherIn = "      ";

    /// <summary>
    /// The text's rows, which put after each other are the text again. A letter that is wider than the space gets a row
    /// of its own all the same, and a text of nothing is one empty row.
    /// </summary>
    /// <param name="text">The line to cut.</param>
    /// <param name="cells">How many cells a row may be. Most letters take one, a Japanese one or an emoji two.</param>
    public static IReadOnlyList<string> Cut(string text, int cells)
    {
        List<string> rows = [];
        int start = 0, used = 0;
        for (int at = 0; at < text.Length;)
        {
            // A letter with the marks on it is one piece.
            int length = StringInfo.GetNextTextElementLength(text, at);
            int needed = CountCells(text.Substring(at, length));
            if (used + needed > cells && at > start)
            {
                rows.Add(text[start..at]);
                (start, used) = (at, 0);
            }

            used += needed;
            at += length;
        }

        rows.Add(text[start..]);
        return rows;
    }

    /// <summary>
    /// The rows of a text from outside, of which only the first starts at the edge, whether the text breaks its lines
    /// itself or is too long for one. So nothing in it can pass for a line of the chat's; a hidden character is its
    /// code.
    /// </summary>
    /// <param name="text">The text, of one line or more.</param>
    /// <param name="cells">How many cells a row may be.</param>
    public static IReadOnlyList<string> CutFurtherIn(string text, int cells)
    {
        string[] lines = [.. VisibleText.EscapeLines(text)];
        string first = Cut(lines[0], cells)[0];

        IEnumerable<string> further = lines.Skip(1);
        if (first.Length < lines[0].Length) further = further.Prepend(lines[0][first.Length..]);
        return further.SelectMany(line => Cut(line, cells - FurtherIn.Length)).Select(row => $"{FurtherIn}{row}")
            .Prepend(first).ToList();
    }

    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => new(0, Cut(text, maxWidth).Max(CountCells));

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) =>
        Cut(text, maxWidth).SelectMany(row => new[] { new Segment(row, style), Segment.LineBreak });

    /// <summary>
    /// How many cells it takes, as Spectre counts them, so a box drawn around the rows and the rows agree.
    /// </summary>
    public static int CountCells(string piece) => new Segment(piece).CellCount();
}
