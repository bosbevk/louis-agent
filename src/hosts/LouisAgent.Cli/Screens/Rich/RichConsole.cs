using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Screens.Rich.Output;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// The one way out to a terminal that shows colour. Whatever text it is given arrives as text alone, in a colour the
/// chat picks, one write is finished before the next begins, and a log message waits until it has a row of its own.
/// </summary>
/// <remarks>
/// Monitor: many threads write here, the chat's, a timer's and any that logs or has a line to show, and each write also
/// moves what stands on the last row. One lock around both is what keeps a message out of the middle of a row, and all
/// behind it needs none.
/// </remarks>
internal sealed class RichConsole : ILinePlace, IDisposable
{
    /// <summary>How many line breaks the screen ends on right under a blank row.</summary>
    public const int BreaksUnderBlankRow = 2;

    /// <summary>Held for every write, so two threads can't write through each other.</summary>
    private readonly Lock _lock = new();

    /// <summary>The terminal, written to under the lock alone.</summary>
    private readonly TerminalOutput _terminal;

    /// <summary>How the rows on it stand, under the same lock.</summary>
    private readonly ScreenRows _rows;

    /// <summary>The terminal has its colour back, and nothing more is written.</summary>
    private bool _isClosed;

    /// <summary>Opens it on a terminal that is known to show colour.</summary>
    /// <param name="output">Where it writes.</param>
    /// <param name="width">How many cells wide it draws; when none is given, as wide as the console's window.</param>
    /// <param name="showsTrueColour">The terminal shows any colour, and not only the sixteen.</param>
    /// <param name="height">How many rows the window has; when none is given, as many as the console's has.</param>
    public RichConsole(TextWriter output, int? width = null, bool showsTrueColour = false, int? height = null)
    {
        ShowsTrueColour = showsTrueColour;
        _terminal = new TerminalOutput(output, width, height, showsTrueColour);
        _rows = new ScreenRows(_terminal);
    }

    /// <summary>
    /// How many cells fit on a row now; a person can change it by resizing the window, and a test by setting it.
    /// </summary>
    public int Width
    {
        get => _terminal.Width;
        set => _terminal.Width = value;
    }

    /// <summary>The terminal shows any colour in 24 bits, so louis-agent's violet can be drawn as it is.</summary>
    public bool ShowsTrueColour { get; }

    /// <summary>How many line breaks the screen ends on: none in the middle of a row.</summary>
    public int Breaks
    {
        get
        {
            lock (_lock) return _rows.Breaks;
        }
    }

    /// <summary>The thread that asks is the one writing now.</summary>
    internal bool IsWriting => _lock.IsHeldByCurrentThread;

    /// <summary>
    /// Writes a piece of text as it comes in, with no line of it moved or cut. A letter cut in two between two pieces
    /// of one style is whole again on the screen.
    /// </summary>
    public void Write(string text, Style style)
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.Write(text, style);
        }
    }

    /// <summary>
    /// Draws a box, a table or any other drawing that ends its last row. Put text from outside in it with its hidden
    /// characters written as codes already: a raw one is measured wrong, and the drawing can then leave a word out.
    /// </summary>
    public void Draw(IRenderable drawing)
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.Draw(() => _terminal.Draw(drawing));
        }
    }

    /// <summary>
    /// Draws the opening, which holds louis-agent's own violet and white. Nothing else in the chat has a colour outside
    /// the sixteen, and on a terminal without them this has none either.
    /// </summary>
    public void DrawBrand(IRenderable drawing)
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.Draw(() => _terminal.DrawBrand(drawing));
        }
    }

    /// <summary>
    /// Shows a log message now, or once there is a place for it. It never waits for that place, and says no when the
    /// terminal has been given back.
    /// </summary>
    public bool TryWriteLog(string message)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            _rows.ShowLog(message);
            return true;
        }
    }

    /// <inheritdoc/>
    public bool TryShow(ChatLine line, string text)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            _rows.ShowLine(line, text);
            return true;
        }
    }

    /// <inheritdoc/>
    public bool TryReplace(ChatLine line, string text)
    {
        // Whether it still waits and the change are one step, or another thread could show the old text in between.
        lock (_lock) return !_isClosed && _rows.TryReplaceLine(line, text);
    }

    /// <summary>
    /// Keeps this on a row of its own under the line a person is typing and the row that turns. It says no when the
    /// terminal has been given back.
    /// </summary>
    /// <param name="text">The text; empty for none.</param>
    public bool TrySetBottomLine(string text)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            _rows.SetBottomLine(text);
            return true;
        }
    }

    /// <summary>
    /// Keeps the log and the program's lines off the screen, whatever is written, until they are let go.
    /// </summary>
    public void HoldLog()
    {
        lock (_lock) _rows.Hold();
    }

    /// <summary>
    /// Lets the log and the program's lines on the screen again. Say it when the row has ended, by the chat or by the
    /// person's own Enter, which this can't see.
    /// </summary>
    public void LetLogGo()
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.LetGo();
        }
    }

    /// <summary>
    /// Shows this on the row that is free, in the place of the picture before it, and leaves it out where a row has
    /// begun or a person types. It says no when the terminal has been given back.
    /// </summary>
    /// <param name="picture">What turns, in the chat's colour.</param>
    /// <param name="words">What the person waits for, with nothing in it hidden.</param>
    public bool TryShowWaiting(string picture, string words)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            var turning = new TurningRow(picture, words);
            _rows.ShowWaiting(turning);
            return true;
        }
    }

    /// <summary>The wait is over, so its row is blank again.</summary>
    public void EndWaiting()
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.EndWaiting();
        }
    }

    /// <summary>
    /// Shows the line a person is typing, in the place of how it was before. The next text ends it: a line break when
    /// they press Enter, or whatever the chat says. It says no when the terminal has been given back.
    /// </summary>
    public bool TryShowTyped(TypedRows typed)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            _rows.ShowTyped(typed);
            return true;
        }
    }

    /// <summary>
    /// Has the person type right after the words the chat has just asked with, so what comes from now on goes above
    /// them. It says no when those words don't stand on a row that is still open.
    /// </summary>
    /// <param name="asked">Those words, with nothing typed yet.</param>
    public bool TryTypeAfter(TypedRows asked)
    {
        lock (_lock) return !_isClosed && _rows.TryTypeAfter(asked);
    }

    /// <summary>
    /// Keeps the line a person is typing for whatever draws it next, which can be a log message or the line's own end.
    /// It says no where no such line stands yet.
    /// </summary>
    public bool TryKeepTyped(TypedRows typed)
    {
        lock (_lock) return !_isClosed && _rows.TryKeepTyped(typed);
    }

    /// <summary>Draws the line a person is typing as it was last kept, if one still stands there.</summary>
    public void RedrawTyped()
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.RedrawTyped();
        }
    }

    /// <summary>Takes the line a person is typing off the screen, if one stands there.</summary>
    public void EraseTyped()
    {
        lock (_lock)
        {
            if (!_isClosed) _rows.EraseTyped();
        }
    }

    /// <summary>
    /// Lets out all that waits and gives the terminal its own colour back, after which nothing more is written. A
    /// terminal that is gone can't be told, and that is no failure.
    /// </summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_isClosed) return;
            _isClosed = true;

            try
            {
                _rows.End();
                _terminal.ResetStyle();
            }
            catch (IOException)
            {
                // There is no terminal left to put right.
            }
        }
    }
}
