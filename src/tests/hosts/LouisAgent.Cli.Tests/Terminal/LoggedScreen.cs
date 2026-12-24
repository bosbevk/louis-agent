using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Terminal.Keys;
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
    /// <param name="keys">What they press, for a chat that reads the keys itself; none where it doesn't.</param>
    public LoggedScreen(int width = 80, TimeProvider? clock = null, bool isTypedOn = false, int height = 24,
        FakeKeys? keys = null)
    {
        Terminal = new FakeTerminal(width, erasesRows: clock is not null, movesCursor: isTypedOn || keys is not null);
        Console.SetError(_stderr);
        Stream = Console.Error;
        var time = clock ?? new FakeTimeProvider();
        Way = new RichConsole(Terminal, width, height: height);
        if (keys is not null) Lines = new KeyboardLines(TextReader.Null, keys.OpenKeyboard());
        Screen = new RichScreen(Way, time, terminal: null, keys: null, ScreenLog.Open(Way, Stream),
            Lines?.Open(Way, time));
    }

    /// <summary>What the person looks at.</summary>
    public FakeTerminal Terminal { get; }

    /// <summary>The way to the terminal.</summary>
    public RichConsole Way { get; }

    /// <summary>What the chat is shown on.</summary>
    public RichScreen Screen { get; }

    /// <summary>Where the lines they type come from; none in a chat that doesn't read the keys itself.</summary>
    public KeyboardLines? Lines { get; }

    /// <summary>What a program shows lines of its own with, once <see cref="OpenChat"/> has opened the chat.</summary>
    public ChatLines OwnLines { get; } = new();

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

    /// <summary>
    /// Opens the chat to the program's own lines as a welcome does, without the card, so a test starts on an empty
    /// screen.
    /// </summary>
    public void OpenChat() => OwnLines.Open(Way);

    /// <summary>The person makes the window this wide.</summary>
    public void Resize(int width)
    {
        Terminal.Resize(width);
        Way.Width = width;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Screen.Dispose();
        Console.SetError(_before);
    }
}
