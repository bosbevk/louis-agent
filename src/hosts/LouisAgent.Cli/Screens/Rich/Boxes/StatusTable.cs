using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Looks;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// The table of what is working in the program. It fits any window, and every text in it shows as the program wrote it.
/// </summary>
internal static class StatusTable
{
    /// <summary>The space around the first column, which stands in from the edge as the chat's own lines do.</summary>
    private static readonly Padding AroundFirst = new(2, 0, 3, 0);

    /// <summary>The space after the second column.</summary>
    private static readonly Padding AfterSecond = new(0, 0, 3, 0);

    /// <summary>A row for each part of the program, with only its word in a colour.</summary>
    public static IRenderable Draw(IReadOnlyList<CliStatus> parts)
    {
        var names = new GridColumn { Padding = AroundFirst };
        var words = new GridColumn { Padding = AfterSecond };
        var notes = new GridColumn();
        var table = new Grid().AddColumn(names).AddColumn(words).AddColumn(notes);

        foreach (var part in parts)
        {
            var name = Cell(part.Name, ScreenColours.Plain);
            var word = Cell(part.Word, ColourOf(part.Level));
            var note = Cell(part.Note ?? "", ScreenColours.Plain);
            table.AddRow(name, word, note);
        }

        return table;
    }

    /// <summary>One text of the program's, with nothing in it hidden.</summary>
    private static CellRows Cell(string text, Style style) => new(VisibleText.Escape(text), style);

    /// <summary>The colour of a word.</summary>
    private static Style ColourOf(CliStatusLevel level) => level switch
    {
        CliStatusLevel.Neutral => ScreenColours.Plain,
        CliStatusLevel.Good => ScreenColours.Good,
        CliStatusLevel.Warning => ScreenColours.Warning,
        CliStatusLevel.Bad => ScreenColours.Bad,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null)
    };
}
