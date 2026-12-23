using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes.Waiting;
using LouisAgent.Cli.Text;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.Live;

/// <summary>
/// The row that turns while the person waits, and says what for. It lives for one wait: once that is let go the row is
/// blank again and nothing of it runs.
/// </summary>
/// <remarks>
/// Resource Acquisition Is Initialization, as .NET's <c>await using</c> has it: the wait's own scope ends the row, so a
/// stop, an error and a question can't be reached with it still turning. Spectre's own spinner isn't safe beside
/// another thread's writes.
/// </remarks>
internal sealed class WaitingLine : IAsyncDisposable
{
    /// <summary>How long a wait lasts before it shows, so a quick reply never flickers.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);

    /// <summary>What turns, one picture after the other.</summary>
    private static readonly Spinner Turning = Spinner.Known.Dots;

    /// <summary>The way to the terminal.</summary>
    private readonly RichConsole _console;

    /// <summary>What the wait is for.</summary>
    private readonly string _words;

    /// <summary>
    /// Has the next picture drawn. It is set for one at a time, so they don't pile up behind a terminal that is held
    /// up.
    /// </summary>
    private readonly ITimer _timer;

    /// <summary>How many pictures were drawn.</summary>
    private int _drawn;

    /// <summary>Begins a wait that says these words, once it has gone on long enough to need them.</summary>
    private WaitingLine(RichConsole console, string words, TimeProvider clock)
    {
        _console = console;
        _words = words;
        // Set going only once it is kept here, since it could go off before that.
        _timer = clock.CreateTimer(_ => DrawNext(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timer.Change(Delay, Timeout.InfiniteTimeSpan);
    }

    /// <summary>How long each picture stands.</summary>
    public static TimeSpan Pace => Turning.Interval;

    /// <summary>Starts it for a wait that begins now.</summary>
    /// <param name="console">The way to the terminal.</param>
    /// <param name="running">The tools that run now; with none, the model is at work.</param>
    /// <param name="clock">Times it.</param>
    public static WaitingLine Start(RichConsole console, IReadOnlyList<string> running, TimeProvider clock) =>
        new(console, Describe(running), clock);

    /// <summary>Draws nothing more. What stands there goes when the wait is let go or the screen closes.</summary>
    public void Stop() => _timer.Dispose();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // A picture may be on its way to the terminal, and drawn after the row was wiped it would stay there.
        await _timer.DisposeAsync();
        _console.EndWaiting();
    }

    /// <summary>What the person waits for.</summary>
    private static string Describe(IReadOnlyList<string> running)
    {
        if (running.Count == 0) return MessageText.Format(CliUserText.WaitingForModel);
        if (running.Count > 1)
        {
            var several = new RunningToolsHoles(running.Count);
            return MessageText.Format(CliUserText.RunningTools, several);
        }

        var one = new RunningToolHoles(VisibleText.Escape(running[0]));
        return MessageText.Format(CliUserText.RunningTool, one);
    }

    /// <summary>Draws the next picture and sets the timer for the one after it, until the screen is closed.</summary>
    private void DrawNext()
    {
        try
        {
            string picture = Turning.Frames[_drawn++ % Turning.Frames.Count];
            if (_console.TryShowWaiting(picture, _words)) _timer.Change(Pace, Timeout.InfiniteTimeSpan);
        }
        catch (Exception)
        {
            // On a timer's thread it would end the program. Whatever is wrong with the terminal, the chat's own next
            // write meets it too, and that is where it is answered.
        }
    }
}
