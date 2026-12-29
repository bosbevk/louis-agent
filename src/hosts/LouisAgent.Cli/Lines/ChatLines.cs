using System.Diagnostics.CodeAnalysis;

namespace LouisAgent.Cli.Lines;

/// <summary>
/// Shows lines of your program's in the open chat, above what a person is typing and each behind the chat's own mark,
/// and keeps one short line at the bottom. Get it from the host's services once <c>ChatLines()</c> is named on the
/// builder, and use it from any thread.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public sealed class ChatLines
{
    /// <summary>Where the lines of the last chat that opened go, closed or not; none before the first.</summary>
    private volatile ILinePlace? _place;

    /// <summary>Begins with no chat open.</summary>
    internal ChatLines()
    {
    }

    /// <summary>
    /// Shows a line now, or once there is a place for it, and never waits for a person. It says no, and writes nothing,
    /// when no chat is open.
    /// </summary>
    /// <param name="text">
    /// The line. With line breaks in it, it stays one line of yours, and a character that would drive the terminal is
    /// written as its code.
    /// </param>
    public bool TryShow(string text) => TryShow(text, out _);

    /// <summary>The same, and gives you the line, so you can replace it while it still waits.</summary>
    /// <param name="text">The line.</param>
    /// <param name="line">The line you gave, when the chat took it.</param>
    public bool TryShow(string text, [NotNullWhen(true)] out ChatLine? line)
    {
        ArgumentNullException.ThrowIfNull(text);
        line = null;
        if (_place is not { } place) return false;

        var given = new ChatLine(place);
        if (!TryReach(() => place.TryShow(given, text))) return false;
        line = given;
        return true;
    }

    /// <summary>
    /// Keeps one short line at the bottom, under what a person is typing and under the sign that turns, until you give
    /// another; a new one waits while a question does. It says no when no chat is open or the chat is plain.
    /// </summary>
    /// <param name="text">
    /// The line, or an empty text for none. A line break or a character that doesn't show is written as its code, and
    /// one too wide for the window is left out.
    /// </param>
    public bool TrySetBottomLine(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _place is { } place && TryReach(() => place.TrySetBottomLine(text));
    }

    /// <summary>A chat has opened, so lines go there from now on. The place itself says when it has closed.</summary>
    internal void Open(ILinePlace place) => _place = place;

    /// <summary>Gives the chat what a program has for it, which it may write at once.</summary>
    private static bool TryReach(Func<bool> give)
    {
        try
        {
            return give();
        }
        catch (Exception)
        {
            // Whatever is wrong with the terminal, it isn't the fault of the code that has something to say.
            return true;
        }
    }
}
