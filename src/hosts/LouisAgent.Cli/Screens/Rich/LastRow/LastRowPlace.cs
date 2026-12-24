using LouisAgent.Cli.Screens.Rich.Output;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.LastRow;

/// <summary>
/// The place under everything else on the screen, and what stands there now. It has no lock of its own: whoever holds
/// it has one.
/// </summary>
/// <param name="terminal">Where it draws.</param>
internal sealed class LastRowPlace(TerminalOutput terminal)
{
    /// <summary>How many rows of what stands here are above the cursor's.</summary>
    private int _rowsAbove;

    /// <summary>
    /// What stands here in words the chat wrote itself, whose rows the terminal broke; none once it was drawn here.
    /// </summary>
    private ILastRow? _takenOver;

    /// <summary>What stands here; none when the place is blank.</summary>
    public ILastRow? Row { get; private set; }

    /// <summary>
    /// Draws it here, in the place of what stood here before. In a window with no room for it the place stays blank.
    /// </summary>
    public void Draw(ILastRow row)
    {
        Erase();
        if (row.Draw(terminal.Width, terminal.Height) is not { } drawn) return;

        // Kept first, so one that breaks off half way is blanked too. How far up it goes is kept last, or a row of the
        // chat's could be blanked with it.
        Row = row;
        Write(drawn.Pieces);
        if (drawn.BeforeCursor is { } before)
        {
            terminal.GoUp(drawn.RowsBelow);
            Write(before);
        }

        _rowsAbove = drawn.RowsAbove;
    }

    /// <summary>
    /// Takes over what the chat has just written itself, as if it had been drawn here, so it can be taken away and
    /// drawn again.
    /// </summary>
    /// <param name="row">How it would be drawn, with the same words.</param>
    public void TakeOver(ILastRow row)
    {
        _rowsAbove = CountRowsAbove(row);
        _takenOver = Row = row;
    }

    /// <summary>
    /// Keeps this for the next drawing, whoever asks for that. What stands here on the screen stays as it is till then.
    /// </summary>
    public void Keep(ILastRow row) => Row = row;

    /// <summary>Blanks the place, if something stands here, with the cursor back at its left edge.</summary>
    public void Erase()
    {
        if (Row is null) return;

        // In a window made wider since, the terminal may have joined the rows it broke. Higher up stand the chat's.
        int above = _takenOver is { } words ? Math.Min(_rowsAbove, CountRowsAbove(words)) : _rowsAbove;
        terminal.GoUp(above);
        (_rowsAbove, _takenOver) = (0, null);
        terminal.EraseBelow();
        // Forgotten last, so when this fails once the next write blanks it.
        Row = null;
    }

    /// <summary>
    /// Lets the chat go on after what stands here, and says whether any of it stays, on a row that is still open.
    /// </summary>
    public bool TryLeave()
    {
        var stays = Row?.Stays ?? [];
        Erase();
        Write(stays);
        return stays.Count > 0;
    }

    /// <summary>How many rows above the cursor's these words take, where the terminal breaks them itself.</summary>
    private int CountRowsAbove(ILastRow words) =>
        // A drawing leaves the last cell of a row free, and the terminal uses it.
        words.Draw(terminal.Width + 1, terminal.Height)?.RowsAbove ?? 0;

    /// <summary>Writes these pieces.</summary>
    private void Write(IReadOnlyList<(string Text, Style Style)> pieces)
    {
        foreach (var (text, style) in pieces) terminal.Write(text, style);
    }
}
