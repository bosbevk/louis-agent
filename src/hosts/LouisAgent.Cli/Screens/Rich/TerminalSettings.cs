using System.Text;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// What the rich chat sets on the terminal while it is open: colour codes that work, and an encoding with every letter
/// in it. Closing it puts both back.
/// </summary>
internal sealed class TerminalSettings : IDisposable
{
    /// <summary>The console's mode as it was.</summary>
    private readonly ConsoleMode _mode = ConsoleMode.Keep();

    /// <summary>The encoding the output had; none when it was left alone.</summary>
    private readonly Encoding? _before;

    /// <summary>Switches the codes on, and the encoding where the terminal follows and a letter is missing.</summary>
    private TerminalSettings(bool takesEncoding)
    {
        _mode.ObeyCodes();

        var encoding = Console.OutputEncoding;
        if (!takesEncoding || HasEveryLetter(encoding)) return;

        // Only the output is set. A new encoding for the input would make .NET throw away the reader a program put in
        // front of the keyboard, and with it any check that reader does on what is typed.
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        _before = encoding;
    }

    /// <summary>
    /// Makes the terminal ready. Take the console's writer after this and not before, since one taken earlier goes on
    /// in the old encoding.
    /// </summary>
    /// <param name="takesEncoding">The terminal reads what is written in the encoding .NET sets.</param>
    public static TerminalSettings Open(bool takesEncoding) => new(takesEncoding);

    /// <summary>Puts the encoding and the mode back.</summary>
    public void Dispose()
    {
        try
        {
            if (_before is not null) Console.OutputEncoding = _before;
        }
        finally
        {
            _mode.Dispose();
        }
    }

    /// <summary>The encoding can write any letter there is, so there is nothing to gain by another.</summary>
    private static bool HasEveryLetter(Encoding encoding) => encoding is UTF8Encoding or UnicodeEncoding;
}
