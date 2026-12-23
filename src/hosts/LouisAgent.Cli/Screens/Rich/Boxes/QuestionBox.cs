using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// A call that waits for the person: whole in a box, however long it is, and under it the line they answer on.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal static class QuestionBox
{
    /// <summary>What a name that was cut ends with.</summary>
    private const string Cut = "...";

    /// <summary>
    /// The cells a tool's name has on the answer line in a window too narrow for that line, enough to know the tool by.
    /// </summary>
    private const int ShortestName = 12;

    /// <summary>The call in its box. Nothing in it is hidden or left out, and none of it has a colour.</summary>
    public static IRenderable DrawCall(AskToRunHoles call)
    {
        var waiting = new CellRows(MessageText.Format(CliUserText.WaitingForYes), ScreenColours.Plain);
        string asked = MessageText.Format(CliUserText.CallToRun, call);
        var whole = new CellRows(VisibleText.Escape(asked), ScreenColours.Plain);
        return new RowsBox(waiting, whole)
        {
            Edge = ScreenColours.Warning,
            SpaceAfter = 1
        };
    }

    /// <summary>
    /// The line the person answers on. It says the tool's name again, since a long call can push it off the screen, and
    /// cuts a long name so the answers fit beside it.
    /// </summary>
    /// <param name="tool">The tool's name.</param>
    /// <param name="cells">How many cells fit on a row.</param>
    public static string OfferAnswers(string tool, int cells)
    {
        // One cell is left for the letter they type.
        int room = Math.Max(cells - NameTool("").Length - 1, ShortestName);
        string name = VisibleText.Escape(tool);
        return NameTool(CellRows.Cut(name, room).Count == 1
            ? name
            : $"{CellRows.Cut(name, room - Cut.Length)[0]}{Cut}");
    }

    /// <summary>The answer line with this name in it.</summary>
    private static string NameTool(string name)
    {
        var tool = new AnswerKeysHoles(name);
        return MessageText.Format(CliUserText.AnswerKeys, tool);
    }
}
