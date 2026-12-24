using System.Text;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Cli.Text;

/// <summary>
/// Writes to the screen as text alone. A character that would move the cursor, start a command of the terminal's or
/// turn the reading order is written as its code, and everything else as it is.
/// </summary>
/// <remarks>
/// Decorator over the screen's own writer. All that the chat prints goes through it, so a new line of the chat's can't
/// forget to guard what a model or a tool put in it.
/// </remarks>
/// <param name="screen">What it writes to.</param>
internal sealed class PlainTextWriter(TextWriter screen) : TextWriter
{
    /// <summary>
    /// The last character was a carriage return, held back until the next one says whether it ends a line.
    /// </summary>
    private bool _returned;

    /// <inheritdoc/>
    public override Encoding Encoding => screen.Encoding;

    /// <summary>A carriage return is held back, so what is written next decides how the row before it ends.</summary>
    public bool HoldsReturn => _returned;

    /// <summary>The text on one line, a line break in it written as its code too.</summary>
    public static string EscapeToOneLine(string text) =>
        string.Concat(text.Select(letter => letter is '\n' || DrivesTheTerminal(letter)
            ? VisibleText.EscapeCharacter(letter)
            : letter.ToString()));

    /// <inheritdoc/>
    public override void Write(char value) => Write(value.ToString());

    /// <inheritdoc/>
    public override void Write(string? value)
    {
        var written = new StringBuilder();
        foreach (char letter in value ?? string.Empty)
        {
            // Before a line feed it is a Windows line break; alone it would write over the line it stands in.
            if (_returned) written.Append(letter is '\n' ? "\r" : VisibleText.EscapeCharacter('\r'));
            _returned = letter is '\r';
            if (_returned) continue;

            // Letter by letter, so a picture whose pair came in two pieces is whole again on the screen.
            written.Append(DrivesTheTerminal(letter) ? VisibleText.EscapeCharacter(letter) : letter.ToString());
        }

        screen.Write(written.ToString());
    }

    /// <summary>
    /// Lets go of all that was held back, so a carriage return still waiting is its code. A reply's pieces are written
    /// with no flush between them, or a line break cut in two would no longer be one.
    /// </summary>
    public override void Flush()
    {
        if (_returned) screen.Write(VisibleText.EscapeCharacter('\r'));
        _returned = false;
        screen.Flush();
    }

    /// <summary>
    /// A control character other than a line feed or a tab, a line or paragraph separator, or one of Unicode's
    /// embeddings, overrides and isolates, which turn the reading order. The marks and joiners that Arabic, Hindi or a
    /// joined picture need are none of these.
    /// </summary>
    private static bool DrivesTheTerminal(char letter) => letter switch
    {
        '\n' or '\t' => false,
        >= '\u2028' and <= '\u202E' => true,
        >= '\u2066' and <= '\u2069' => true,
        _ => char.IsControl(letter)
    };
}
