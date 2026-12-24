using System.Text;
using LouisAgent.Cli.Lines;

namespace LouisAgent.Cli.Screens.Rich.Live;

/// <summary>
/// Stands in for stderr while the rich chat is open, so a log line goes to the terminal the chat's own way and finds a
/// place there. Whoever logs never waits for a person, and nothing that is wrong with the terminal reaches them.
/// </summary>
/// <remarks>
/// Adapter: core's logger, and anything else in the program, writes text to stderr in whatever pieces it likes, and the
/// screen wants whole messages. Core needn't know that there is a screen.
/// </remarks>
internal sealed class ScreenLog : TextWriter
{
    /// <summary>
    /// Held while the pieces of a message are put together, since the chat closes the log from a thread of its own.
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>The pieces of a message whose end hasn't come yet.</summary>
    private readonly StringBuilder _message = new();

    /// <summary>The way to the terminal.</summary>
    private readonly RichConsole _console;

    /// <summary>Stderr as it was, for what comes once the way to the terminal is closed.</summary>
    private readonly TextWriter _before;

    /// <summary>Sends the log to this screen, and to stderr as it was once the screen is closed.</summary>
    private ScreenLog(RichConsole console, TextWriter before)
    {
        _console = console;
        _before = before;
    }

    /// <inheritdoc/>
    public override Encoding Encoding => _before.Encoding;

    /// <summary>Takes stderr over until it is given back.</summary>
    /// <param name="console">The way to the terminal.</param>
    /// <param name="before">Stderr as it is to be given back.</param>
    public static ScreenLog Open(RichConsole console, TextWriter before)
    {
        var log = new ScreenLog(console, before);
        Console.SetError(log);
        return log;
    }

    /// <inheritdoc/>
    public override void Write(char value) => Write(value.ToString());

    /// <summary>
    /// Takes a piece of a message. One that ends in a line break ends the message, and a line break inside it doesn't,
    /// so what comes after that can't pass for a message of its own.
    /// </summary>
    public override void Write(string? value)
    {
        if (string.IsNullOrEmpty(value)) return;

        string message;
        lock (_lock)
        {
            _message.Append(value);
            // One that never ends may not grow for ever.
            if (!value.EndsWith('\n') && _message.Length <= HeldMessages.MostLogCharacters) return;
            message = TakeMessage();
        }

        Pass(message);
    }

    /// <summary>Lets a message go that has no end yet.</summary>
    public override void Flush()
    {
        string message;
        lock (_lock) message = TakeMessage();

        if (message.Length > 0) Pass(message);
    }

    /// <summary>
    /// Gives stderr back as it was. Whoever still holds this one can go on writing to it, and it lands there too.
    /// </summary>
    public void GiveBack()
    {
        Console.SetError(_before);
        Flush();
    }

    /// <summary>Hands over the pieces that are there, and starts again.</summary>
    private string TakeMessage()
    {
        string message = _message.ToString();
        _message.Clear();
        return message;
    }

    /// <summary>Passes a message on to the screen, or to stderr as it was once the screen is closed.</summary>
    private void Pass(string message)
    {
        try
        {
            if (!_console.TryWriteLog(message)) _before.Write(message);
        }
        catch (Exception)
        {
            // Whatever is wrong with the terminal, it isn't the fault of the code that logs, and there is no other
            // place to say so.
        }
    }
}
