using System.Text;
using LouisAgent.Cli.Screens.Rich.Typing;

namespace LouisAgent.Cli.Tests.Terminal;

/// <summary>
/// A person at a keyboard whose keys wait until something takes them, as in a real terminal. A line is made of the keys
/// that wait already, and only then of what they type next.
/// </summary>
/// <param name="terminal">Shows each key as it is read, and notes what was done with the keys.</param>
/// <param name="typed">What they type each time the chat has nothing left to read; then the input ends.</param>
internal sealed class FakeKeyboard(FakeTerminal terminal, params string[] typed) : TextReader
{
    /// <summary>Noted when a line is asked for.</summary>
    public const string LineAsked = "a line is asked for";

    /// <summary>Noted for each key that is thrown away.</summary>
    public const string KeyThrownAway = "a key is thrown away";

    /// <summary>Noted when the keys are read one by one or looked at, which the chat never does.</summary>
    public const string KeyRead = "a key is read";

    /// <summary>What they type next.</summary>
    private readonly Queue<string> _typed = new(typed);

    /// <summary>The keys nothing has taken yet.</summary>
    private readonly Queue<char> _waiting = new();

    /// <summary>They press these keys now, whatever the chat is doing. An Enter is a line feed.</summary>
    public void Press(string keys)
    {
        foreach (char key in keys) _waiting.Enqueue(key);
    }

    /// <summary>The keys of this keyboard, for the screen to throw away.</summary>
    public EarlyKeys OpenEarlyKeys() => new(() => _waiting.Count > 0, ThrowOneAway);

    /// <inheritdoc/>
    public override string? ReadLine()
    {
        terminal.Note(LineAsked);
        var line = new StringBuilder();
        while (true)
        {
            while (_waiting.TryDequeue(out char key))
            {
                terminal.Echo(key);
                if (key is '\n') return line.ToString();
                line.Append(key);
            }

            if (!_typed.TryDequeue(out string? next)) return null;
            Press(next);
        }
    }

    /// <inheritdoc/>
    public override int Peek()
    {
        terminal.Note(KeyRead);
        return _waiting.TryPeek(out char key) ? key : -1;
    }

    /// <inheritdoc/>
    public override int Read()
    {
        terminal.Note(KeyRead);
        return _waiting.TryDequeue(out char key) ? key : -1;
    }

    /// <summary>Takes the key that waits longest, and shows it nowhere.</summary>
    private void ThrowOneAway()
    {
        terminal.Note(KeyThrownAway);
        _waiting.Dequeue();
    }
}
