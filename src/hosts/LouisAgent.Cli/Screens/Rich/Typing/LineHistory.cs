namespace LouisAgent.Cli.Screens.Rich.Typing;

/// <summary>
/// The messages a person sent in this chat, for Up and Down to bring back. It is in memory alone, and gone with the
/// chat.
/// </summary>
internal sealed class LineHistory
{
    /// <summary>The messages, the oldest first.</summary>
    private readonly List<string> _messages = [];

    /// <summary>Keeps a message. A blank one, or the last one sent once more, adds nothing.</summary>
    public void Keep(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || message == Find(1)) return;
        _messages.Add(message);
    }

    /// <summary>The message so many steps back, or nothing when there is none there.</summary>
    /// <param name="stepsBack">One is the last message sent, two the one before it.</param>
    public string? Find(int stepsBack) =>
        stepsBack > 0 && stepsBack <= _messages.Count ? _messages[^stepsBack] : null;
}
