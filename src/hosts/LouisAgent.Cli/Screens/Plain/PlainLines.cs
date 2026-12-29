using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Text;

namespace LouisAgent.Cli.Screens.Plain;

/// <summary>
/// The program's lines in a plain chat, which wait until the chat comes for them. Whoever has one never writes it, so
/// it can't land in the middle of what the chat or a person is writing.
/// </summary>
internal sealed class PlainLines : ILinePlace
{
    /// <summary>Held while a line is kept, replaced or handed over, and never while one is written.</summary>
    private readonly Lock _lock = new();

    /// <summary>What waits; the log isn't among it, since a plain chat leaves stderr alone.</summary>
    private readonly HeldMessages _held = new();

    /// <summary>The chat has closed.</summary>
    private bool _isClosed;

    /// <inheritdoc/>
    public bool TryShow(ChatLine line, string text)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            _held.AddLine(line, text);
            return true;
        }
    }

    /// <inheritdoc/>
    public bool TryReplace(ChatLine line, string text)
    {
        lock (_lock) return _held.TryReplace(line, text);
    }

    /// <summary>Always no: the terminal itself shows what is typed here, so nothing can stand under it.</summary>
    public bool TrySetBottomLine(string text) => false;

    /// <summary>Hands over the rows of all that waits, each ended; an empty text when nothing does.</summary>
    public string TakeRows()
    {
        IReadOnlyList<HeldMessage> messages;
        lock (_lock) messages = _held.TakeAll();

        return string.Concat(messages.Select(message =>
            $"{message.Mark}{FurtherRow.SetIn(message.Text.TrimEnd('\r', '\n'))}{Environment.NewLine}"));
    }

    /// <summary>Takes no line any more, and hands over the rows of those that still waited.</summary>
    public string Close()
    {
        lock (_lock) _isClosed = true;
        return TakeRows();
    }
}
