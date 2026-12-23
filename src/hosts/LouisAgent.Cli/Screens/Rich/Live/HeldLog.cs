using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;

namespace LouisAgent.Cli.Screens.Rich.Live;

/// <summary>
/// The log messages that wait for a place on the screen, oldest first. There is an end to how much waits, and past it
/// the oldest are left out and counted.
/// </summary>
/// <remarks>
/// Bounded Buffer that drops the oldest. One that made whoever logs wait for room would stop the agent until a person
/// answers, and the newest messages say how things stand now. It has no lock of its own: whoever holds it has one.
/// </remarks>
internal sealed class HeldLog
{
    /// <summary>
    /// How many characters wait at the most: about a thousand messages, and a ninth of what a terminal lets a person
    /// scroll back to, so the call they answered is still there to read.
    /// </summary>
    public const int MostCharacters = 100_000;

    /// <summary>What a message that was cut ends with.</summary>
    private const string Cut = "…";

    /// <summary>What waits, oldest first.</summary>
    private readonly Queue<string> _messages = new();

    /// <summary>How many characters wait.</summary>
    private int _characters;

    /// <summary>How many messages found no room since the last time everything was handed over.</summary>
    private long _leftOut;

    /// <summary>Nothing waits.</summary>
    public bool IsEmpty => _messages.Count == 0;

    /// <summary>
    /// Keeps a message, and leaves out as many of the oldest as it needs the room of. One longer than all the room
    /// there is keeps its start.
    /// </summary>
    public void Add(string message)
    {
        string kept = message.Length > MostCharacters ? $"{message[..(MostCharacters - Cut.Length)]}{Cut}" : message;
        _messages.Enqueue(kept);
        _characters += kept.Length;

        while (_characters > MostCharacters)
        {
            _characters -= _messages.Dequeue().Length;
            _leftOut++;
        }
    }

    /// <summary>
    /// Hands over everything that waits, a message each. Where some were left out, the first says how many, which is
    /// where the gap is.
    /// </summary>
    public IReadOnlyList<string> TakeAll()
    {
        List<string> all = [];
        if (_leftOut > 0)
        {
            var leftOut = new LogMessagesLeftOutHoles(_leftOut);
            all.Add(MessageText.Format(CliUserText.LogMessagesLeftOut, leftOut));
        }

        all.AddRange(_messages);
        _messages.Clear();
        (_characters, _leftOut) = (0, 0);
        return all;
    }
}
