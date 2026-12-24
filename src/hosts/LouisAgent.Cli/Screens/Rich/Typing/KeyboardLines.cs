using System.Reflection;

namespace LouisAgent.Cli.Screens.Rich.Typing;

/// <summary>
/// The program's input, with the chat's own typing in it while a chat in colour is open. At any other time every read
/// goes straight through to the reader it was put in front of.
/// </summary>
/// <remarks>
/// Proxy for .NET's own reader. A reader of the program's stands in front of this one, so it gets each finished line
/// first, a message and an answer alike, and what it does with them still holds.
/// </remarks>
/// <param name="before">The reader it stands in front of.</param>
/// <param name="keyboard">Where the keys come from while a chat is open.</param>
internal sealed class KeyboardLines(TextReader before, Keyboard keyboard) : TextReader
{
    /// <summary>What .NET calls the reader inside the one it hands out.</summary>
    private const string InsideName = "_in";

    /// <summary>Held while it is put in, or a chat opens.</summary>
    private static readonly Lock Placing = new();

    /// <summary>The one of this process, since it has one terminal; none before a program first asks for it.</summary>
    private static KeyboardLines? _ofProcess;

    /// <summary>The reader it stands in front of.</summary>
    private volatile TextReader _before = before;

    /// <summary>What a person types in the last chat that opened, closed or not.</summary>
    private volatile ChatTyping? _typing;

    /// <summary>The typing of the chat that is open; none when every read goes straight through.</summary>
    private ChatTyping? Typing => _typing is { IsClosed: false } typing ? typing : null;

    /// <summary>
    /// Puts the one of this process in <see cref="Console.In"/>, if .NET's own reader is there. In front of a program's
    /// reader it would take the lines that one is there to see, so then it is left out and the chat reads as ever.
    /// </summary>
    public static KeyboardLines PutIn()
    {
        lock (Placing)
        {
            var now = Console.In;
            _ofProcess ??= new KeyboardLines(now, Keyboard.OfTerminal());
            if (!IsNetsOwn(now)) return _ofProcess;

            _ofProcess._before = now;
            Console.SetIn(_ofProcess);
            return _ofProcess;
        }
    }

    /// <summary>
    /// Begins the typing of a chat that opens, until that is let go. A second chat beside it gets none, since one
    /// terminal has room for one line being typed.
    /// </summary>
    /// <param name="console">The chat's way to the terminal.</param>
    /// <param name="clock">Times how often a line is drawn.</param>
    public ChatTyping? Open(RichConsole console, TimeProvider clock)
    {
        lock (Placing)
        {
            if (Typing is not null) return null;
            return _typing = new ChatTyping(console, keyboard, clock);
        }
    }

    /// <inheritdoc/>
    public override string? ReadLine() => Typing is { } typing ? typing.ReadLine() : _before.ReadLine();

    /// <summary>The next character, or minus one when none has come yet. In an open chat it never waits.</summary>
    public override int Peek() => Typing is { } typing ? typing.Peek() : _before.Peek();

    /// <inheritdoc/>
    public override int Read()
    {
        if (Typing is not { } typing) return _before.Read();

        Span<char> next = stackalloc char[1];
        return typing.Read(next) == 0 ? -1 : next[0];
    }

    /// <summary>
    /// Reads characters into the buffer. In an open chat it is done at the end of a line, so nobody waits for a line
    /// they didn't ask for.
    /// </summary>
    public override int Read(char[] buffer, int index, int count) => Typing is { } typing
        ? typing.Read(buffer.AsSpan(index, count))
        : _before.Read(buffer, index, count);

    /// <summary>
    /// Whether this is the reader .NET made for the console, and not one that a program put there. Where that isn't
    /// certain the answer is no, so no program's check is ever gone around.
    /// </summary>
    internal static bool IsNetsOwn(TextReader reader)
    {
        // .NET has no way to ask, and wraps both alike, so this looks inside the wrapping. A later .NET may have
        // another one.
        // Only inside .NET's own wrapping: a program's reader may keep another one under the same name.
        if (!IsOfTheConsole(reader)) return false;

        var field = reader.GetType().GetField(InsideName, BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(reader) switch
        {
            // A program's own kind of stream reader is its own, whatever it reads. One on no input at all can be .NET's
            // or a program's that shuts the input off, and with it .NET has no keyboard to take keys from.
            StreamReader file when file.GetType().Assembly == typeof(StreamReader).Assembly =>
                IsOfTheConsole(file.BaseStream),
            { } inside => IsOfTheConsole(inside),
            _ => false
        };
    }

    /// <summary>Whether it is a type of .NET's console itself.</summary>
    private static bool IsOfTheConsole(object part) => part.GetType().Assembly == typeof(Console).Assembly;
}
