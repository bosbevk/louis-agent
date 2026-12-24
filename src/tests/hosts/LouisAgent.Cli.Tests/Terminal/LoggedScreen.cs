using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Terminal;

/// <summary>
/// A rich screen that has stderr, as in a real terminal, so a test can write to the log and read what a person sees.
/// Letting it go puts the test run's own stderr back; a test that uses it can't run beside others.
/// </summary>
internal sealed class LoggedScreen : IDisposable
{
    /// <summary>Longer than any one write takes, and shorter than a person takes to answer.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>The test run's own stderr.</summary>
    private readonly TextWriter _before = Console.Error;

    /// <summary>What reached the stderr the screen found.</summary>
    private readonly StringWriter _stderr = new();

    /// <summary>Opens the screen on a terminal this wide.</summary>
    /// <param name="width">How many cells fit on a row.</param>
    /// <param name="clock">Times what turns while the person waits; with none, time stands still.</param>
    /// <param name="isTypedOn">The person types on it, so its last rows are drawn again and again.</param>
    /// <param name="height">How many rows the window has.</param>
    public LoggedScreen(int width = 80, TimeProvider? clock = null, bool isTypedOn = false, int height = 24)
    {
        Terminal = new FakeTerminal(width, erasesRows: clock is not null, movesCursor: isTypedOn);
        Console.SetError(_stderr);
        Stream = Console.Error;
        Way = new RichConsole(Terminal, width, height: height);
        Screen = new RichScreen(Way, clock ?? new FakeTimeProvider(), terminal: null, keys: null,
            ScreenLog.Open(Way, Stream));
    }

    /// <summary>What the person looks at.</summary>
    public FakeTerminal Terminal { get; }

    /// <summary>The way to the terminal.</summary>
    public RichConsole Way { get; }

    /// <summary>What the chat is shown on.</summary>
    public RichScreen Screen { get; }

    /// <summary>The stderr the screen found when it opened.</summary>
    public TextWriter Stream { get; }

    /// <summary>What was written to that stderr.</summary>
    public string Errors => _stderr.ToString();

    /// <summary>
    /// Writes a message as core's logger does, whole and in one go, on a thread of its own. It fails the test when the
    /// thread has to wait for a person.
    /// </summary>
    public static void Log(string message) => OnAnotherThread(() => Console.Error.Write($"{message}\n"));

    /// <summary>Does this on a thread of its own, and fails the test when it doesn't end.</summary>
    public static void OnAnotherThread(Action work)
    {
        var thread = new Thread(work.Invoke) { IsBackground = true };
        thread.Start();
        Assert.That(thread.Join(Patience), Is.True, "it waits for something that doesn't come");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Screen.Dispose();
        Console.SetError(_before);
    }
}
