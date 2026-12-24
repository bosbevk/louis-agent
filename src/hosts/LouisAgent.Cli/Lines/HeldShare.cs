namespace LouisAgent.Cli.Lines;

/// <summary>
/// The messages of one kind that wait, oldest first. There is an end to how much waits, and past it the oldest are left
/// out and counted.
/// </summary>
/// <remarks>
/// Bounded Buffer that drops the oldest. One that made whoever comes with a message wait for room would stop the agent
/// until a person answers, and the newest messages say how things stand now.
/// </remarks>
/// <param name="mostCharacters">How many characters wait at the most.</param>
/// <param name="sayLeftOut">Says that this many found no room.</param>
internal sealed class HeldShare(int mostCharacters, Func<long, string> sayLeftOut)
{
    /// <summary>What a message that was cut ends with.</summary>
    private const string Cut = "…";

    /// <summary>What waits, oldest first.</summary>
    private readonly LinkedList<HeldMessage> _messages = new();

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
    public void Add(HeldMessage message)
    {
        string text = message.Text;
        var kept = text.Length > mostCharacters
            ? message with { Text = $"{text[..(mostCharacters - Cut.Length)]}{Cut}" }
            : message;
        _messages.AddLast(kept);
        _characters += kept.Room;

        while (_characters > mostCharacters)
        {
            Remove(_messages.First!);
            _leftOut++;
        }
    }

    /// <summary>
    /// Keeps this message in the place of the one that is the same line. It says no when that one waits no longer, and
    /// then keeps nothing.
    /// </summary>
    public bool TryReplace(HeldMessage message)
    {
        for (var node = _messages.First; node is not null; node = node.Next)
        {
            if (node.Value.Line != message.Line) continue;
            Remove(node);
            Add(message);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Hands over everything that waits. Where some were left out, the first says how many, which is where the gap is.
    /// </summary>
    public IReadOnlyList<HeldMessage> TakeAll()
    {
        List<HeldMessage> all = [.. _messages];
        if (_leftOut > 0) all.Insert(0, new HeldMessage(all[0].Order, sayLeftOut(_leftOut)));

        _messages.Clear();
        (_characters, _leftOut) = (0, 0);
        return all;
    }

    /// <summary>Takes one out, and its room is free again.</summary>
    private void Remove(LinkedListNode<HeldMessage> node)
    {
        _messages.Remove(node);
        _characters -= node.Value.Room;
    }
}
