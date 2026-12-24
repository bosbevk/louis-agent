using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes.Held;

namespace LouisAgent.Cli.Lines;

/// <summary>
/// The log messages and the program's lines that wait for a place on the screen, in the order they came. Each kind has
/// room of its own, so a flood of one never pushes out the other.
/// </summary>
/// <remarks>It has no lock of its own: whoever holds it has one.</remarks>
internal sealed class HeldMessages
{
    /// <summary>
    /// How many characters of the log wait at the most: about a thousand messages, and a ninth of what a terminal lets
    /// a person scroll back to, so the call they answered is still there to read.
    /// </summary>
    public const int MostLogCharacters = 100_000;

    /// <summary>How many characters of the program's lines wait at the most: about a hundred lines.</summary>
    public const int MostLineCharacters = 10_000;

    /// <summary>The log's.</summary>
    private readonly HeldShare _log = new(MostLogCharacters, SayLogLeftOut);

    /// <summary>The program's.</summary>
    private readonly HeldShare _lines = new(MostLineCharacters, SayLinesLeftOut);

    /// <summary>How many came so far.</summary>
    private long _came;

    /// <summary>Nothing waits.</summary>
    public bool IsEmpty => _log.IsEmpty && _lines.IsEmpty;

    /// <summary>Keeps a message of the log.</summary>
    public void AddLog(string message) => _log.Add(new HeldMessage(++_came, message));

    /// <summary>Keeps a line of the program's.</summary>
    public void AddLine(ChatLine line, string text) => _lines.Add(new HeldMessage(++_came, text, line));

    /// <summary>
    /// Gives a line that still waits this text, and puts it after all that waits. It says no when the line was handed
    /// over already, or found no room.
    /// </summary>
    public bool TryReplace(ChatLine line, string text) => _lines.TryReplace(new HeldMessage(++_came, text, line));

    /// <summary>
    /// Hands over everything that waits, a message each. Where some of a kind were left out, one that says how many
    /// stands before the first of that kind.
    /// </summary>
    public IReadOnlyList<string> TakeAll() =>
        _log.TakeAll().Concat(_lines.TakeAll()).OrderBy(message => message.Order).Select(message => message.Text)
            .ToList();

    /// <summary>Says how many messages of the log found no room.</summary>
    private static string SayLogLeftOut(long count)
    {
        var leftOut = new LogMessagesLeftOutHoles(count);
        return MessageText.Format(CliUserText.LogMessagesLeftOut, leftOut);
    }

    /// <summary>Says how many of the program's lines found no room.</summary>
    private static string SayLinesLeftOut(long count)
    {
        var leftOut = new ProgramLinesLeftOutHoles(count);
        return MessageText.Format(CliUserText.ProgramLinesLeftOut, leftOut);
    }
}
