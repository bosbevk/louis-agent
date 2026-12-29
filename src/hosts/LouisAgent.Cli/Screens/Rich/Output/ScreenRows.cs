using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Screens.Rich.LastRow;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.Output;

/// <summary>
/// How the rows on the screen stand: whether one is open, what turns or is typed under them, and what waits for a row
/// of its own. It has no lock of its own, so only <see cref="RichConsole"/> has one of these, and uses it under its
/// lock.
/// </summary>
/// <param name="terminal">Where it writes.</param>
internal sealed class ScreenRows(TerminalOutput terminal)
{
    /// <summary>What turns or is typed under everything else.</summary>
    private readonly LastRowPlace _last = new(terminal);

    /// <summary>The log messages and the program's lines that wait for a place on the screen.</summary>
    private readonly HeldMessages _held = new();

    /// <summary>They wait, wherever the last row ends.</summary>
    private bool _isHolding;

    /// <summary>The bottom line the program gave last, which may still wait to be drawn; empty for none.</summary>
    private string _bottom = string.Empty;

    /// <summary>
    /// How many line breaks the screen ends on, apart from what turns or is typed there: none in the middle of a row.
    /// </summary>
    public int Breaks { get; private set; } = 1;

    /// <summary>A row has begun, or its line break is half written.</summary>
    private bool IsRowOpen => Breaks == 0 || terminal.HoldsReturn;

    /// <summary>
    /// Writes a piece of text as it comes in, and then what waited for the end of a row, if it has one.
    /// </summary>
    public void Write(string text, Style style)
    {
        LeaveLastRow();
        terminal.Write(text, style);

        int end = text.TrimEnd('\r', '\n').Length;
        int breaks = text.AsSpan(end).Count('\n');
        Breaks = end == 0 ? Breaks + breaks : breaks;
        WriteHeld();
    }

    /// <summary>Has a drawing drawn, which ends the row it stands on.</summary>
    public void Draw(Action draw)
    {
        LeaveLastRow();
        draw();
        Breaks = 1;
        WriteHeld();
    }

    /// <summary>Shows a log message now, or once there is a place for it.</summary>
    public void ShowLog(string message)
    {
        _held.AddLog(message);
        WriteHeld();
    }

    /// <summary>Shows a line of the program's now, or once there is a place for it.</summary>
    public void ShowLine(ChatLine line, string text)
    {
        _held.AddLine(line, text);
        WriteHeld();
    }

    /// <summary>Gives a line that still waits this text. It says no when the line waits no longer.</summary>
    public bool TryReplaceLine(ChatLine line, string text) => _held.TryReplace(line, text);

    /// <summary>
    /// Keeps this at the bottom from now on, and draws it under what stands there, at once or when the log is let go.
    /// </summary>
    /// <param name="shown">The text, with nothing in it hidden; empty for none.</param>
    public void SetBottomLine(string shown)
    {
        _bottom = shown;
        ShowBottomLine();
    }

    /// <summary>Has all that waits go on waiting, whatever is written, until it is let go.</summary>
    public void Hold() => _isHolding = true;

    /// <summary>
    /// Lets what waits on the screen again. The row has ended, by the chat or by the person's own Enter, which this
    /// can't see.
    /// </summary>
    public void LetGo()
    {
        _isHolding = false;
        Breaks = Math.Max(Breaks, 1);
        ShowBottomLine();
        WriteHeld();
    }

    /// <summary>
    /// Shows this on the row that is free, and leaves it out where a row has begun or a person types.
    /// </summary>
    public void ShowWaiting(TurningRow turning)
    {
        if (IsRowOpen || _isHolding || _last.Row is TypedRows) return;
        _last.Draw(turning);
    }

    /// <summary>The wait is over, so its row is blank again.</summary>
    public void EndWaiting()
    {
        if (_last.Row is TurningRow) _last.Erase();
    }

    /// <summary>Shows the line a person is typing, in the place of how it was before.</summary>
    public void ShowTyped(TypedRows typed)
    {
        // It is drawn from the left edge on, where the chat's own words may still stand.
        EndOpenRow();
        _last.Draw(typed);
    }

    /// <summary>
    /// Has the person type right after the words the chat has just asked with. It says no when those don't stand on a
    /// row that is still open.
    /// </summary>
    public bool TryTypeAfter(TypedRows asked)
    {
        if (Breaks > 0) return false;
        _last.TakeOver(asked);
        // The row they stand on is the last one's now, and the one above it had ended.
        Breaks = 1;
        return true;
    }

    /// <summary>
    /// Keeps the line a person is typing for whatever draws it next. It says no where no such line stands yet.
    /// </summary>
    public bool TryKeepTyped(TypedRows typed)
    {
        if (_last.Row is not TypedRows) return false;
        _last.Keep(typed);
        return true;
    }

    /// <summary>Draws the line a person is typing as it was last kept, if one still stands there.</summary>
    public void RedrawTyped()
    {
        if (_last.Row is TypedRows typed) _last.Draw(typed);
    }

    /// <summary>Takes the line a person is typing off the screen, if one stands there.</summary>
    public void EraseTyped()
    {
        if (_last.Row is TypedRows) _last.Erase();
    }

    /// <summary>
    /// The terminal is given back, so what turns goes and all that waits comes out, on rows of its own, whoever has the
    /// row there is.
    /// </summary>
    public void End()
    {
        // No Enter of theirs has ended this row, and whoever writes next, such as a shell, would go on behind it.
        bool isTyping = _last.Row is TypedRows;
        LeaveLastRow();
        terminal.Flush();
        if (_held.IsEmpty && !isTyping) return;

        _isHolding = false;
        EndOpenRow();
    }

    /// <summary>
    /// Draws the newest bottom line. It stays as it is while what waits is held, so nothing on the screen moves under a
    /// question a person reads.
    /// </summary>
    private void ShowBottomLine()
    {
        if (_isHolding || _last.Bottom == _bottom) return;
        _last.Bottom = _bottom;
        if (_last.Row is { } row) _last.Draw(row);
    }

    /// <summary>
    /// Writes what waits, once there is a row for it. What turns or is typed there goes on under it.
    /// </summary>
    private void WriteHeld()
    {
        if (_held.IsEmpty || IsRowOpen || _isHolding) return;

        var last = _last.Row;
        _last.Erase();
        // The rows are cut now and not as a message comes in, since the window can change while it waits.
        int width = terminal.Width;
        foreach (var message in _held.TakeAll()) WriteMessage(message, width);
        Breaks = 1;
        if (last is not null) _last.Draw(last);
    }

    /// <summary>Writes one that waited on rows of its own, with only the mark of a program's line in colour.</summary>
    private void WriteMessage(HeldMessage message, int width)
    {
        var rows = CellRows.CutFurtherIn($"{message.Mark}{message.Text.TrimEnd('\r', '\n')}", width);
        // In a window of one cell the first row holds no more than the mark's star.
        int marked = Math.Min(message.Mark.Length, rows[0].Length);
        if (marked > 0) terminal.Write(rows[0][..marked], ScreenColours.Accent);

        terminal.Write($"{rows[0][marked..]}{Environment.NewLine}", ScreenColours.Plain);
        foreach (string row in rows.Skip(1)) terminal.Write($"{row}{Environment.NewLine}", ScreenColours.Plain);
    }

    /// <summary>
    /// Makes room for what comes next: what turns goes, and what a person typed stays with its row open.
    /// </summary>
    private void LeaveLastRow()
    {
        if (_last.TryLeave()) Breaks = 0;
    }

    /// <summary>Ends the row that has begun, if one has, and lets out what waited for that.</summary>
    private void EndOpenRow()
    {
        if (IsRowOpen)
        {
            terminal.Flush();
            terminal.Write(Environment.NewLine, ScreenColours.Plain);
            Breaks = Math.Max(Breaks, 1);
        }

        WriteHeld();
    }
}
