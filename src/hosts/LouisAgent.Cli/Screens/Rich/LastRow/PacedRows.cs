namespace LouisAgent.Cli.Screens.Rich.LastRow;

/// <summary>
/// Shows the line a person is typing as fast as they type, and draws a long paste only now and then. Whatever is
/// written above it, or ends it, finds the whole line there.
/// </summary>
/// <remarks>
/// Throttle, with a last call: a key after a pause is drawn at once, and of many in a row the last one always is. A
/// drawing for each of 5,000 pasted letters holds a person up for seconds, since each one writes the line again.
/// </remarks>
internal sealed class PacedRows : IDisposable
{
    /// <summary>How long a drawing stands at the least, too short to notice while typing.</summary>
    public static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(30);

    /// <summary>Held for each key and for the timer, so they agree on what is still to be drawn.</summary>
    private readonly Lock _lock = new();

    /// <summary>The way to the terminal.</summary>
    private readonly RichConsole _console;

    /// <summary>Times it.</summary>
    private readonly TimeProvider _clock;

    /// <summary>Has the last of many keys drawn.</summary>
    private readonly ITimer _timer;

    /// <summary>When the line was last drawn; none before the first time.</summary>
    private long? _drawnAt;

    /// <summary>The timer is set.</summary>
    private bool _isSet;

    /// <summary>Begins with nothing typed.</summary>
    /// <param name="console">The way to the terminal.</param>
    /// <param name="clock">Times it.</param>
    public PacedRows(RichConsole console, TimeProvider clock)
    {
        _console = console;
        _clock = clock;
        _timer = clock.CreateTimer(_ => DrawLast(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Shows the line as it is now, at once or a moment later. It says no when the terminal has been given back.
    /// </summary>
    public bool TryShow(TypedRows typed)
    {
        lock (_lock)
        {
            var left = _drawnAt is { } drawnAt ? Pace - _clock.GetElapsedTime(drawnAt) : TimeSpan.Zero;
            // A line that doesn't stand there yet is drawn at once, however soon after the one before it.
            if (left > TimeSpan.Zero && _console.TryKeepTyped(typed))
            {
                if (!_isSet) _isSet = _timer.Change(left, Timeout.InfiniteTimeSpan);
                return true;
            }

            bool isShown = _console.TryShowTyped(typed);
            _drawnAt = _clock.GetTimestamp();
            return isShown;
        }
    }

    /// <summary>Draws nothing more by itself. What stands there goes when the chat writes on.</summary>
    public void Dispose() => _timer.Dispose();

    /// <summary>Draws the line as the last key left it, if it still stands there.</summary>
    private void DrawLast()
    {
        try
        {
            lock (_lock)
            {
                _isSet = false;
                _console.RedrawTyped();
                _drawnAt = _clock.GetTimestamp();
            }
        }
        catch (Exception)
        {
            // On a timer's thread it would end the program. Whatever is wrong with the terminal, the next key meets it
            // too, and that is where it is answered.
        }
    }
}
