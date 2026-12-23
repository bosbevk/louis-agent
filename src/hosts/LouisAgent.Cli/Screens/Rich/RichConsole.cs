using LouisAgent.Cli.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// The one way out to a terminal that shows colour. Whatever text it is given arrives as text alone, in a colour the
/// chat picks, and one write is finished before the next begins.
/// </summary>
/// <remarks>
/// Protection Proxy over Spectre's console. That console would also write a code, follow a link, read a key or take a
/// text for styling, so it is kept in here and handed to nobody, and what this class offers is all the chat can do.
/// </remarks>
internal sealed class RichConsole : IDisposable
{
    /// <summary>Held for every write, so two threads can't write through each other.</summary>
    private readonly Lock _lock = new();

    /// <summary>What draws.</summary>
    private readonly IAnsiConsole _console;

    /// <summary>Where text goes that is shown as it comes in, on the same terminal.</summary>
    private readonly PlainTextWriter _text;

    /// <summary>The style the terminal writes in now.</summary>
    private Style _style = ScreenColours.Plain;

    /// <summary>The terminal has its colour back, and nothing more is written.</summary>
    private bool _isClosed;

    /// <summary>Opens it on a terminal that is known to show colour.</summary>
    /// <param name="output">Where it writes.</param>
    /// <param name="width">How many cells wide it draws; when none is given, as wide as the console's window.</param>
    public RichConsole(TextWriter output, int? width = null)
    {
        // Spectre guesses nothing here: whoever opens this has asked whether the terminal shows colour, and a guess
        // about a build server would let a test draw there what no terminal draws.
        var settings = new AnsiConsoleSettings
        {
            Ansi = AnsiSupport.Yes,
            ColorSystem = ColorSystemSupport.Standard,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
            Out = new AnsiConsoleOutput(output)
        };
        _console = AnsiConsole.Create(settings);
        if (width is { } cells) _console.Profile.Width = cells;

        _text = new PlainTextWriter(output);
    }

    /// <summary>How many cells fit on a row now; a person can change it by resizing the window.</summary>
    public int Width => _console.Profile.Width;

    /// <summary>The thread that asks is the one writing now.</summary>
    internal bool IsWriting => _lock.IsHeldByCurrentThread;

    /// <summary>
    /// Whether the terminal behind this writer shows colour. Asking can switch the codes on in a Windows console, so
    /// keep its mode around the question.
    /// </summary>
    public static bool FindsColour(TextWriter output)
    {
        var found = AnsiCapabilities.Create(output);
        return found.Ansi && found.ColorSystem != ColorSystem.NoColors;
    }

    /// <summary>
    /// Writes a piece of text as it comes in, with no line of it moved or cut. A letter cut in two between two pieces
    /// of one style is whole again on the screen.
    /// </summary>
    public void Write(string text, Style style)
    {
        lock (_lock)
        {
            if (_isClosed) return;
            ChangeStyle(style);
            _text.Write(text);
        }
    }

    /// <summary>
    /// Draws a box, a table or any other drawing. Put text from outside in it with its hidden characters written as
    /// codes already: a raw one is measured wrong, and the drawing can then leave a word out.
    /// </summary>
    public void Draw(IRenderable drawing)
    {
        lock (_lock)
        {
            if (_isClosed) return;
            // Let go of a carriage return that still waits for its line feed, or it would come after the drawing.
            _text.Flush();
            ChangeStyle(ScreenColours.Plain);
            _console.Write(new GuardedDrawing(drawing));
        }
    }

    /// <summary>
    /// Gives the terminal its own colour back, after which nothing more is written. A terminal that is gone can't be
    /// told, and that is no failure.
    /// </summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_isClosed) return;
            _isClosed = true;

            try
            {
                _text.Flush();
                // Said whatever colour we think is on, since a write that failed half way may have left another.
                _console.WriteAnsi(codes => codes.ResetStyle());
            }
            catch (IOException)
            {
                // There is no terminal left to put right.
            }
        }
    }

    /// <summary>
    /// Goes over to another style. Pieces of one style share one opening and one closing code, since a code between
    /// the two halves of a letter would break it.
    /// </summary>
    private void ChangeStyle(Style style)
    {
        if (style == _style) return;

        _text.Flush();
        if (_style != ScreenColours.Plain) _console.WriteAnsi(codes => codes.ResetStyle());
        if (style != ScreenColours.Plain) _console.WriteAnsi(codes => codes.Style(style));
        _style = style;
    }
}
