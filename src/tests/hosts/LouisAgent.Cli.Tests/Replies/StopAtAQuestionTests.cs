using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using LouisAgent.Cli.Tests.Terminal.Time;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;
using static LouisAgent.Cli.Tests.Paying.PayScript;

namespace LouisAgent.Cli.Tests.Replies;

/// <summary>
/// On Windows a Ctrl+C at a question ends the read first, and the chat hears of the key just after. So no line may be
/// a stop that is still on its way, or the real end of the input.
/// </summary>
[NonParallelizable]
public class StopAtAQuestionTests
{
    /// <summary>What the model says whenever it calls nothing.</summary>
    private const string Done = "All done.";

    /// <summary>Longer than anything here takes.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>
    /// A stop that comes just after its read gave no line stops the reply and not the program. Nothing is paid, then
    /// or with the next message, and each call comes back as not run.
    /// </summary>
    [TestCase(false, true, TestName = "The key follows the read: at the first question, in colour")]
    [TestCase(false, false, TestName = "The key follows the read: at the first question, in plain text")]
    [TestCase(true, true, TestName = "The key follows the read: at the second question, in colour")]
    [TestCase(true, false, TestName = "The key follows the read: at the second question, in plain text")]
    public async Task AStopJustAfterItsRead_StopsTheReplyAlone(bool isAtTheSecond, bool isRich)
    {
        ConsoleChat? chat = null;
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var goesOn = new List<bool>();
        void Press() => LoggedScreen.OnAnotherThread(() => goesOn.Add(chat!.OnCtrlC()));
        string?[] lines = isAtTheSecond ? ["pay", "y", null, "hello", "exit"] : ["pay", null, "hello", "exit"];
        int next = Array.IndexOf(lines, null) + 2;
        // With no wait for the key to come in, it comes at the next read, as it would for a person.
        var person = new Person(lines) { Reading = read => { if (read == next && goesOn.Count == 0) Press(); } };
        chat = new ConsoleChat(Engine(tools, Pays(5, 7), Says(Done)), Open(terminal, isRich), person,
            new NoticedClock(Press));

        await chat.RunAsync().WaitAsync(Patience);

        string[] rows = [.. terminal.ReadRows().Select(row => row.Trim())];
        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.EqualTo(new[] { true }), "the program goes on");
            Assert.That(rows.Count(row => row == "[stopped]"), Is.EqualTo(1));
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(rows.Count(row => row.StartsWith("not run, Pay amount=")), Is.EqualTo(2));
            Assert.That(rows, Does.Contain(Done), "hello has its own reply, on a screen still open");
            Assert.That(person.LinesRead, Is.EqualTo(lines.Length), "the chat went on to exit");
        });
    }

    /// <summary>
    /// Where the chat reads the keys itself, no key of the terminal's ends the read, so the stop does. Nothing is paid,
    /// also not for a y that was typed by then or for a stop that came while the question was drawn.
    /// </summary>
    [TestCase(false, TestName = "The stop ends the read: with a y typed")]
    [TestCase(true, TestName = "The stop ends the read: as the question is drawn")]
    public async Task WhereTheChatReadsTheKeys_AStop_EndsTheRead(bool isAsItIsDrawn)
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        ConsoleChat? chat = null;
        var tools = new PayTools();
        var goesOn = new List<bool>();
        void Press() => LoggedScreen.OnAnotherThread(() => goesOn.Add(chat!.OnCtrlC()));
        opened.Terminal.Writing += () =>
        {
            // The call is in its box by now, and the line they answer on isn't there yet.
            if (isAsItIsDrawn && goesOn.Count == 0 && opened.Terminal.UnknownCodes.Count == 0
                && opened.Terminal.ReadRows().Any(row => row.Contains("Run Pay"))) Press();
        };
        var person = new NoticedReader(opened.Lines!);
        chat = new ConsoleChat(Engine(tools, Pays(5), Says(Done)), opened.Screen, person);

        var running = Task.Run(() => chat.RunAsync()).WaitAsync(Patience);
        await person.WaitForReadAsync();
        keys.Press("pay\r");
        await person.WaitForReadAsync();
        if (!isAsItIsDrawn)
        {
            keys.Press("y");
            keys.WaitUntilAsked();
            Press();
        }

        // The stop reaches the question on a thread of its own, so what is typed waits for the read at You.
        await person.WaitForReadAsync();
        keys.Press("hello\rexit\r");
        await running;

        string[] rows = [.. opened.Terminal.ReadRows().Select(row => row.Trim())];
        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.EqualTo(new[] { true }), "the program goes on");
            Assert.That(rows.Count(row => row == "[stopped]"), Is.EqualTo(1));
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(rows, Does.Contain("You: hello"), "not a key of the next message is lost");
            Assert.That(rows, Does.Contain(Done));
        });
    }

    /// <summary>
    /// With no stop the input has really ended. The chat waits its moment out, then ends without paying and without
    /// saying that it was stopped.
    /// </summary>
    [Test]
    public async Task NoLineAndNoStop_EndsTheChat_OnceTheWaitIsOver()
    {
        var tools = new PayTools();
        var output = new StringWriter();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = new NoticedClock(waiting.SetResult);
        var chat = new ConsoleChat(Engine(tools, Pays(5)), new Person("pay", null), output, clock);

        var running = chat.RunAsync();
        var first = await Task.WhenAny(running, waiting.Task).WaitAsync(Patience);
        clock.Advance(ConsoleAsk.StopFollowsWithin - TimeSpan.FromMilliseconds(1));
        bool wasOver = running.IsCompleted;
        clock.Advance(TimeSpan.FromMilliseconds(1));
        await running.WaitAsync(Patience);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.SameAs(waiting.Task), "it waits before it takes the input for ended");
            Assert.That(wasOver, Is.False);
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(output.ToString(), Does.Not.Contain("[stopped]"));
        });
    }

    /// <summary>
    /// A stop that comes later than the chat waits finds no reply, so the program ends, with nothing paid and the
    /// terminal put back.
    /// </summary>
    [Test]
    public async Task AStopAfterTheWait_EndsTheProgram_AndPaysNothing()
    {
        ConsoleChat? chat = null;
        var tools = new PayTools();
        var settings = new TerminalSettings();
        bool goesOn = true;
        bool wasPutBack = false;
        var person = new Person("pay", null, "hello")
        {
            Reading = read =>
            {
                if (read != 3) return;
                LoggedScreen.OnAnotherThread(() => goesOn = chat!.OnCtrlC());
                wasPutBack = settings.IsPutBack;
            }
        };
        var screen = Open(new FakeTerminal(80), isRich: true, settings);
        chat = new ConsoleChat(Engine(tools, Pays(5), Says(Done)), screen, person, new HurriedClock());

        await chat.RunAsync().WaitAsync(Patience);

        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.False, "the program is left to end");
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(wasPutBack, Is.True, "before the program ends, not after");
        });
    }

    /// <summary>A second press while the first is still being carried out stops the same reply, and no more.</summary>
    [Test]
    public async Task TwoPressesDuringAReply_StopThatReplyAlone()
    {
        ConsoleChat? chat = null;
        var goesOn = new List<bool>();
        var output = new StringWriter();
        var model = new FakeChatClient(_ =>
        {
            goesOn.Add(chat!.OnCtrlC());
            goesOn.Add(chat.OnCtrlC());
            throw new OperationCanceledException();
        }, _ => new ChatResponse(Says(Done)));
        chat = new ConsoleChat(On(model, new PayTools()), new Person("think", "hello", "exit"), output);

        await chat.RunAsync().WaitAsync(Patience);

        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.EqualTo(new[] { true, true }));
            Assert.That(output.ToString(), Does.Contain(Done), "the next message has its reply");
        });
    }

    /// <summary>A reader the program put in front of the keyboard gives every line, in the order it is asked.</summary>
    [Test]
    public async Task AProgramsOwnReader_GetsEveryLine_InOrder()
    {
        var tools = new PayTools();
        var output = new StringWriter();
        var person = new Person("pay", "y", "n", "hello", "exit");
        var replies = new[] { Pays(5, 7), Says("Paid one."), Says(Done) };

        await new ConsoleChat(Engine(tools, replies), person, output).RunAsync().WaitAsync(Patience);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }), "the yes was for the first and the no for the second");
            Assert.That(output.ToString(), Does.Contain(Done), "hello was the next message");
            Assert.That(person.LinesRead, Is.EqualTo(5));
        });
    }

    /// <summary>The screen of a chat on this terminal.</summary>
    private static IChatScreen Open(FakeTerminal terminal, bool isRich, TerminalSettings? settings = null)
    {
        if (!isRich) return new PlainScreen(terminal);

        var noKeys = new EarlyKeys(() => false, () => { });
        return new RichScreen(new RichConsole(terminal, 80), new FakeTimeProvider(), settings, noKeys);
    }

    /// <summary>What the chat set on the terminal.</summary>
    private sealed class TerminalSettings : IDisposable
    {
        /// <summary>The terminal is as it was before the chat.</summary>
        public bool IsPutBack { get; private set; }

        /// <inheritdoc/>
        public void Dispose() => IsPutBack = true;
    }

    /// <summary>A program's reader that tells the test as each read begins, by which time the chat has asked.</summary>
    private sealed class NoticedReader(TextReader input) : TextReader
    {
        /// <summary>The reads that began and that the test hasn't waited for yet.</summary>
        private readonly SemaphoreSlim _begun = new(0);

        /// <summary>Waits for the next read, and fails the test when none comes.</summary>
        public async Task WaitForReadAsync() => Assert.That(await _begun.WaitAsync(Patience), Is.True, "nobody reads");

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            _begun.Release();
            return input.ReadLine();
        }
    }

    /// <summary>Someone who gives these lines, a null for a read without one, and none after the last.</summary>
    private sealed class Person(params string?[] lines) : TextReader
    {
        /// <summary>How many lines were asked for.</summary>
        public int LinesRead { get; private set; }

        /// <summary>Happens as each line is asked for, by its number, the first being one.</summary>
        public Action<int> Reading { get; init; } = _ => { };

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            Reading(++LinesRead);
            return LinesRead <= lines.Length ? lines[LinesRead - 1] : null;
        }
    }
}
