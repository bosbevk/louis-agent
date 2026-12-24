using LouisAgent.Cli.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Output;

/// <summary>
/// What reaches the terminal: text in a style, drawings, and the few codes that move the cursor and blank rows. It has
/// no lock of its own, so only <see cref="RichConsole"/> has one of these, and writes to it under its lock.
/// </summary>
/// <remarks>
/// Protection Proxy over Spectre's console. That console would also write a code, follow a link, read a key or take a
/// text for styling, so it is kept in here and handed to nobody.
/// </remarks>
internal sealed class TerminalOutput
{
    /// <summary>
    /// What a terminal calls all from the cursor to the end, when it is told to blank a part of the screen.
    /// </summary>
    private const int ToTheEnd = 0;

    /// <summary>What draws.</summary>
    private readonly IAnsiConsole _console;

    /// <summary>What draws louis-agent's own violet and white, on the same terminal.</summary>
    private readonly IAnsiConsole _brand;

    /// <summary>The terminal itself, for the one code of the chat's that goes to the left edge.</summary>
    private readonly TextWriter _output;

    /// <summary>Where text goes that is shown as it comes in, on the same terminal.</summary>
    private readonly PlainTextWriter _text;

    /// <summary>The style the terminal writes in now.</summary>
    private Style _style = ScreenColours.Plain;

    /// <summary>Opens it on a terminal that is known to show colour.</summary>
    /// <param name="output">Where it writes.</param>
    /// <param name="width">How many cells wide it draws; when none is given, as wide as the console's window.</param>
    /// <param name="height">How many rows the window has; when none is given, as many as the console's has.</param>
    /// <param name="showsTrueColour">The terminal shows any colour, and not only the sixteen.</param>
    public TerminalOutput(TextWriter output, int? width, int? height, bool showsTrueColour)
    {
        _console = Open(output, width, ColorSystemSupport.Standard);
        _brand = Open(output, width, showsTrueColour ? ColorSystemSupport.TrueColor : ColorSystemSupport.Standard);
        if (height is { } rows) _console.Profile.Height = rows;
        _output = output;
        _text = new PlainTextWriter(output);
    }

    /// <summary>
    /// How many cells fit on a row now; a person can change it by resizing the window, and a test by setting it.
    /// </summary>
    public int Width
    {
        get => _console.Profile.Width;
        set => _console.Profile.Width = _brand.Profile.Width = value;
    }

    /// <summary>How many rows the window has now.</summary>
    public int Height => _console.Profile.Height;

    /// <summary>A line break is half written, so what comes next decides how the row ends.</summary>
    public bool HoldsReturn => _text.HoldsReturn;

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
    /// Whether the terminal behind this writer shows any colour in 24 bits. Keep the console's mode around this
    /// question too.
    /// </summary>
    public static bool FindsTrueColour(TextWriter output)
    {
        var found = AnsiCapabilities.Create(output);
        return found.Ansi && found.ColorSystem == ColorSystem.TrueColor;
    }

    /// <summary>Writes a piece of text. A letter cut in two between two pieces of one style is whole again.</summary>
    public void Write(string text, Style style)
    {
        ChangeStyle(style);
        _text.Write(text);
    }

    /// <summary>Draws this, after all of the text before it and in none of its colours.</summary>
    public void Draw(IRenderable drawing) => DrawOn(_console, drawing);

    /// <summary>The same for the opening, which has louis-agent's own colours where the terminal shows them.</summary>
    public void DrawBrand(IRenderable drawing) => DrawOn(_brand, drawing);

    /// <summary>Goes to the left edge, this many rows up.</summary>
    public void GoUp(int rows)
    {
        _output.Write('\r');
        // No rows is no code, since a terminal reads a zero there as one.
        if (rows > 0) _console.WriteAnsi(codes => codes.CursorUp(rows));
    }

    /// <summary>Blanks the screen from the cursor on.</summary>
    public void EraseBelow() => _console.WriteAnsi(codes => codes.EraseInDisplay(ToTheEnd));

    /// <summary>Lets go of a carriage return that still waits for its line feed, as its code.</summary>
    public void Flush() => _text.Flush();

    /// <summary>
    /// Gives the terminal its own colour back. It is said whatever colour we think is on, since a write that failed
    /// half way may have left another.
    /// </summary>
    public void ResetStyle() => _console.WriteAnsi(codes => codes.ResetStyle());

    /// <summary>
    /// What draws on this terminal in these colours. Spectre guesses nothing: whoever opens it has asked what the
    /// terminal shows, and a guess about a build server would let a test draw there what no terminal draws.
    /// </summary>
    private static IAnsiConsole Open(TextWriter output, int? width, ColorSystemSupport colours)
    {
        var settings = new AnsiConsoleSettings
        {
            Ansi = AnsiSupport.Yes,
            ColorSystem = colours,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
            Out = new AnsiConsoleOutput(output)
        };
        var console = AnsiConsole.Create(settings);
        if (width is { } cells) console.Profile.Width = cells;
        return console;
    }

    /// <summary>Draws on this one of the two consoles.</summary>
    private void DrawOn(IAnsiConsole console, IRenderable drawing)
    {
        // Or a carriage return that waits would come after the drawing.
        _text.Flush();
        ChangeStyle(ScreenColours.Plain);
        console.Write(new GuardedDrawing(drawing));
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
