using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Screens.Rich.Output;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// The one way out to a terminal that shows colour. Whatever text it is given arrives as text alone, in a colour the
/// chat picks, one write is finished before the next begins, and a log message waits until it has a row of its own.
/// </summary>
/// <remarks>
/// Monitor: many threads write here, the chat's, a timer's and any that logs, and each write also moves what stands on
/// the last row. One lock around both is what keeps a message out of the middle of a row.
/// </remarks>
internal sealed class RichConsole : IDisposable
{
    /// <summary>How many line breaks the screen ends on right under a blank row.</summary>
    public const int BreaksUnderBlankRow = 2;

    /// <summary>Held for every write, so two threads can't write through each other.</summary>
    private readonly Lock _lock = new();

    /// <summary>The terminal, written to under the lock alone.</summary>
    private readonly TerminalOutput _terminal;

    /// <summary>What turns or is typed under everything else.</summary>
    private readonly LastRowPlace _last;

    /// <summary>The log messages that wait for a place on the screen.</summary>
    private readonly HeldLog _held = new();

    /// <summary>The log waits, wherever the last row ends.</summary>
    private bool _isHolding;

    /// <summary>How many line breaks the screen ends on, apart from what turns or is typed there.</summary>
    private int _breaks = 1;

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
        _last = new LastRowPlace(_terminal);
    }

    /// <summary>How many cells fit on a row now; a person can change it by resizing the window.</summary>
    public int Width => _terminal.Width;

    /// <summary>The terminal shows any colour in 24 bits, so louis-agent's violet can be drawn as it is.</summary>
    public bool ShowsTrueColour { get; }

    /// <summary>How many line breaks the screen ends on: none in the middle of a row.</summary>
    public int Breaks
    {
        get
        {
            lock (_lock) return _breaks;
        }
    }

    /// <summary>The thread that asks is the one writing now.</summary>
    internal bool IsWriting => _lock.IsHeldByCurrentThread;

    /// <summary>A row has begun, or its line break is half written.</summary>
    private bool IsRowOpen => _breaks == 0 || _terminal.HoldsReturn;

    /// <summary>
    /// Writes a piece of text as it comes in, with no line of it moved or cut. A letter cut in two between two pieces
    /// of one style is whole again on the screen.
    /// </summary>
    public void Write(string text, Style style)
    {
        lock (_lock)
        {
            if (_isClosed) return;
            LeaveLastRow();
            _terminal.Write(text, style);

            int end = text.TrimEnd('\r', '\n').Length;
            int breaks = text.AsSpan(end).Count('\n');
            _breaks = end == 0 ? _breaks + breaks : breaks;
            WriteHeldLog();
        }
    }

    /// <summary>
    /// Draws a box, a table or any other drawing that ends its last row. Put text from outside in it with its hidden
    /// characters written as codes already: a raw one is measured wrong, and the drawing can then leave a word out.
    /// </summary>
    public void Draw(IRenderable drawing) => DrawWith(_terminal.Draw, drawing);

    /// <summary>
    /// Draws the opening, which holds louis-agent's own violet and white. Nothing else in the chat has a colour outside
    /// the sixteen, and on a terminal without them this has none either.
    /// </summary>
    public void DrawBrand(IRenderable drawing) => DrawWith(_terminal.DrawBrand, drawing);

    /// <summary>
    /// Shows a log message now, or once there is a place for it. It never waits for that place, and says no when the
    /// terminal has been given back.
    /// </summary>
    public bool TryWriteLog(string message)
    {
        lock (_lock)
        {
            if (_isClosed) return false;
            _held.Add(message);
            WriteHeldLog();
            return true;
        }
    }

    /// <summary>Keeps the log off the screen, whatever is written, until it is let go.</summary>
    public void HoldLog()
    {
        lock (_lock) _isHolding = true;
    }

    /// <summary>
    /// Lets the log on the screen again. Say it when the row has ended, by the chat or by the person's own Enter, which
    /// this can't see.
    /// </summary>
    public void LetLogGo()
    {
        lock (_lock)
        {
            if (_isClosed) return;
            _isHolding = false;
            _breaks = Math.Max(_breaks, 1);
            WriteHeldLog();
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
            if (IsRowOpen || _isHolding || _last.Row is TypedRows) return true;
            _last.Draw(new TurningRow(picture, words));
            return true;
        }
    }

    /// <summary>The wait is over, so its row is blank again.</summary>
    public void EndWaiting()
    {
        lock (_lock)
        {
            if (!_isClosed && _last.Row is TurningRow) _last.Erase();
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
            // It is drawn from the left edge on, where the chat's own words may still stand.
            EndOpenRow();
            _last.Draw(typed);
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
        lock (_lock)
        {
            if (_isClosed || _breaks > 0) return false;
            _last.TakeOver(asked);
            // The row they stand on is the last one's now, and the one above it had ended.
            _breaks = 1;
            return true;
        }
    }

    /// <summary>
    /// Keeps the line a person is typing for whatever draws it next, which can be a log message or the line's own end.
    /// It says no where no such line stands yet.
    /// </summary>
    public bool TryKeepTyped(TypedRows typed)
    {
        lock (_lock)
        {
            if (_isClosed || _last.Row is not TypedRows) return false;
            _last.Keep(typed);
            return true;
        }
    }

    /// <summary>Draws the line a person is typing as it was last kept, if one still stands there.</summary>
    public void RedrawTyped()
    {
        lock (_lock)
        {
            if (!_isClosed && _last.Row is TypedRows typed) _last.Draw(typed);
        }
    }

    /// <summary>
    /// Lets out the log that waits and gives the terminal its own colour back, after which nothing more is written. A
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
                LeaveLastRow();
                _terminal.Flush();
                WriteLastOfLog();
                _terminal.ResetStyle();
            }
            catch (IOException)
            {
                // There is no terminal left to put right.
            }
        }
    }

    /// <summary>Draws this, and ends the row it stands on.</summary>
    private void DrawWith(Action<IRenderable> draw, IRenderable drawing)
    {
        lock (_lock)
        {
            if (_isClosed) return;
            LeaveLastRow();
            draw(drawing);
            _breaks = 1;
            WriteHeldLog();
        }
    }

    /// <summary>
    /// Writes the log that waits, once there is a row for it. What turns or is typed there goes on under it.
    /// </summary>
    private void WriteHeldLog()
    {
        if (_held.IsEmpty || IsRowOpen || _isHolding) return;

        var last = _last.Row;
        _last.Erase();
        // The rows are cut now and not as a message comes in, since the window can change while it waits.
        int width = Width;
        foreach (string message in _held.TakeAll())
            foreach (string row in CellRows.CutFurtherIn(message.TrimEnd('\r', '\n'), width))
                _terminal.Write($"{row}{Environment.NewLine}", ScreenColours.Plain);
        _breaks = 1;
        if (last is not null) _last.Draw(last);
    }

    /// <summary>
    /// Writes the log that waits as the terminal is given back, on rows of its own, whoever has the row there is.
    /// </summary>
    private void WriteLastOfLog()
    {
        if (_held.IsEmpty) return;

        _isHolding = false;
        EndOpenRow();
    }

    /// <summary>
    /// Makes room for what comes next: what turns goes, and what a person typed stays with its row open.
    /// </summary>
    private void LeaveLastRow()
    {
        if (_last.TryLeave()) _breaks = 0;
    }

    /// <summary>Ends the row that has begun, if one has, and lets out the log that waited for that.</summary>
    private void EndOpenRow()
    {
        if (IsRowOpen)
        {
            _terminal.Flush();
            _terminal.Write(Environment.NewLine, ScreenColours.Plain);
            _breaks = Math.Max(_breaks, 1);
        }

        WriteHeldLog();
    }
}
