using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// The program's name in a box, and the table of what is working. Both fit any window, and every text in them shows as
/// the program wrote it.
/// </summary>
internal static class WelcomeCard
{
    /// <summary>The space around the first column, which stands in from the edge as the chat's own lines do.</summary>
    private static readonly Padding AroundFirst = new(2, 0, 3, 0);

    /// <summary>The space after the second column.</summary>
    private static readonly Padding AfterSecond = new(0, 0, 3, 0);

    /// <summary>The name in its box, or the chat's own when the program gave none.</summary>
    public static IRenderable DrawName(string? name)
    {
        string shown = string.IsNullOrWhiteSpace(name) ? MessageText.Format(CliUserText.ChatName) : name;
        return new RowsBox(Cell(shown, ScreenColours.Plain));
    }

    /// <summary>A row for each part of the program, with only its word in a colour.</summary>
    public static IRenderable DrawStatus(IReadOnlyList<CliStatus> parts)
    {
        var table = new Grid();
        table.AddColumn(new GridColumn { Padding = AroundFirst });
        table.AddColumn(new GridColumn { Padding = AfterSecond });
        table.AddColumn(new GridColumn());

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
