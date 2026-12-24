using System.Diagnostics.CodeAnalysis;

namespace LouisAgent.Cli.Lines;

/// <summary>Shows lines of your program's in the open chat, above what a person is typing.</summary>
/// <remarks>
/// Get it from the host's services, once <c>ChatLines()</c> is named on the builder. Any thread may use it. A line with
/// line breaks in it stays one line of yours, each further row set in, and an empty one is a blank row. A character
/// that would drive the terminal is written as its code.
/// </remarks>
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
    /// <param name="text">The line.</param>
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
        if (!TryGive(place, given, text)) return false;
        line = given;
        return true;
    }

    /// <summary>A chat has opened, so lines go there from now on. The place itself says when it has closed.</summary>
    internal void Open(ILinePlace place) => _place = place;

    /// <summary>Gives the line to the chat, which may write it at once.</summary>
    private static bool TryGive(ILinePlace place, ChatLine line, string text)
    {
        try
        {
            return place.TryShow(line, text);
        }
        catch (Exception)
        {
            // Whatever is wrong with the terminal, it isn't the fault of the code that has something to say.
            return true;
        }
    }
}
