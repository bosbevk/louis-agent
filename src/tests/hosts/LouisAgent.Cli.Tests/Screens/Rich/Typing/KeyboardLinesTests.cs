using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;
using static LouisAgent.Cli.Tests.Paying.PayScript;

namespace LouisAgent.Cli.Tests.Screens.Rich.Typing;

/// <summary>
/// In a chat that reads the keys itself, a person's line is shown as they type it and comes whole at their Enter, first
/// to the program's own reader. A read can be ended, and no key they typed for the chat is lost by that.
/// </summary>
[NonParallelizable]
public class KeyboardLinesTests
{
    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>What the person presses.</summary>
    private FakeKeys _keys = null!;

    /// <summary>The screen they look at.</summary>
    private LoggedScreen _opened = null!;

    /// <summary>The time, which stands still until it is moved.</summary>
    private FakeTimeProvider _clock = null!;

    /// <summary>The chat's typing, as a program's reader finds it under its own.</summary>
    private KeyboardLines Lines => _opened.Lines!;

    /// <summary>Opens a chat that reads the keys itself.</summary>
    [SetUp]
    public void Open()
    {
        (_keys, _clock) = (new FakeKeys(), new FakeTimeProvider());
        _opened = new LoggedScreen(clock: _clock, keys: _keys);
    }

    /// <summary>Closes it, and ends the thread that waits for a key.</summary>
    [TearDown]
    public void Close()
    {
        _opened.Dispose();
        _keys.Dispose();
    }

    /// <summary>
    /// A reader a program put in front gets each finished line, a message and an answer, and what it makes of an answer
    /// counts.
    /// </summary>
    [Test]
    public async Task AProgramsOwnReader_GetsEachLine_AtYouAndAtAQuestion()
    {
        var tools = new PayTools();
        var own = new RefusingReader(Lines);
        var running = Run(tools, own, Pays(5), Says(Done));

        foreach (string typed in new[] { "pay\r", "y\r", "exit\r" })
        {
            _keys.WaitUntilAsked();
            _keys.Press(typed);
        }

        await running;

        Assert.Multiple(() =>
        {
            Assert.That(own.Given, Is.EqualTo(new[] { "pay", "y", "exit" }));
            Assert.That(tools.Paid, Is.Empty, "it made a no of the yes");
        });
    }

    /// <summary>
    /// What is typed shows after the words that ask for it, changed in the middle too, and Enter ends the row.
    /// </summary>
    [Test]
    public async Task ALine_ShowsAsItIsTyped_AndComesAtEnter()
    {
        _opened.Screen.AskForMessage();
        var reading = ReadLine();
        _keys.WaitUntilAsked();
        var empty = _opened.Terminal.ReadRowsWithCursor();
        _keys.Press("helo");
        _keys.Press(ConsoleKey.LeftArrow);
        _keys.Press("l");
        var typed = ReadTyped();
        _keys.Press("\r");
        string? line = await reading;

        Assert.Multiple(() =>
        {
            Assert.That(empty, Is.EqualTo(new[] { "You: |" }));
            Assert.That(typed, Is.EqualTo(new[] { "You: hell|o" }));
            Assert.That(line, Is.EqualTo("hello"));
            Assert.That(_opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(new[] { "You: hello", "|" }));
        });
    }

    /// <summary>The words that ask can be longer than the window is wide, and stand there once all the same.</summary>
    [Test]
    public async Task InANarrowWindow_TheAnswerLine_StandsThereOnce()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(20, _clock, keys: keys);
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        string asked = Join(opened);

        var reading = Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);
        keys.WaitUntilAsked();
        keys.Press("n");
        keys.WaitUntilAsked();
        string answered = Join(opened);
        keys.Press("\r");
        await reading;

        Assert.That(answered, Is.EqualTo($"{asked}n"));
    }

    /// <summary>
    /// Keys are taken only while a line is asked for, so what is typed during a reply waits in the terminal and is the
    /// next line.
    /// </summary>
    [Test]
    public async Task WhatIsTypedDuringAReply_WaitsInTheTerminal()
    {
        _opened.Screen.AskForMessage();
        var first = ReadLine();
        _keys.Press("one\r");
        await first;

        _keys.Press("two\r");
        int waiting = _keys.Waiting;
        _opened.Screen.AskForMessage();
        string? second = await ReadLine();

        Assert.Multiple(() =>
        {
            Assert.That(waiting, Is.EqualTo(4));
            Assert.That(second, Is.EqualTo("two"));
        });
    }

    /// <summary>
    /// A return and the line feed right after it are one line break, as in a text pasted from Windows, and a line feed
    /// by itself is one too.
    /// </summary>
    [Test]
    public async Task APastedText_GivesALineForEachBreak()
    {
        _keys.Press("one\r\ntwo\nthree\r\n\rfour\r");

        var lines = new List<string?>();
        for (int at = 0; at < 5; at++) lines.Add(await AskAndRead());

        Assert.That(lines, Is.EqualTo(new[] { "one", "two", "three", "", "four" }));
    }

    /// <summary>
    /// Up brings back the message sent before, never an answer, and at a question nothing. A line nobody said anything
    /// about is taken for an answer.
    /// </summary>
    [Test]
    public async Task Up_BringsBackMessagesAlone()
    {
        _keys.Press("pay him\r");
        await AskAndRead();

        _opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        string? answer = await PressUpAndRead("y\r");
        string? unsaid = await PressUpAndRead("n\r");
        _opened.Screen.AskForMessage();
        string? message = await PressUpAndRead("\r");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo("y"));
            Assert.That(unsaid, Is.EqualTo("n"));
            Assert.That(message, Is.EqualTo("pay him"));
        });
    }

    /// <summary>
    /// A tool can ask for a line too, with words of its own that the chat knows nothing of. The person then types under
    /// them, and both stay to be read.
    /// </summary>
    [Test]
    public async Task ALineSomethingElseAsksFor_IsTypedOnARowOfItsOwn()
    {
        foreach (char letter in "Your name? ") _opened.Terminal.Echo(letter);

        var reading = ReadLine();
        _keys.WaitUntilAsked();
        _keys.Press("Ann");
        var typed = ReadTyped();
        _keys.Press("\r");

        Assert.That(typed, Is.EqualTo(new[] { "Your name? ", "Ann|" }));
        Assert.That(await reading, Is.EqualTo("Ann"));
    }

    /// <summary>
    /// A read that is ended gives no line, and neither does one after it until the chat asks again. The key that the
    /// terminal still brings is the first of the next message.
    /// </summary>
    [Test]
    public async Task AnEndedRead_GivesNoLine_AndLosesNoKey()
    {
        _opened.Screen.AskForMessage();
        var ended = ReadLine();
        _keys.WaitUntilAsked();
        _opened.Screen.EndRead();
        string? none = await ended;
        string? again = await ReadLine();

        _keys.Press("hello\r");
        string? next = await AskAndRead();

        Assert.Multiple(() =>
        {
            Assert.That(none, Is.Null);
            Assert.That(again, Is.Null);
            Assert.That(next, Is.EqualTo("hello"));
        });
    }

    /// <summary>
    /// A read can be ended before it begins, since a program's reader may come to it late. Ended after its line came,
    /// it leaves the next one alone.
    /// </summary>
    [Test]
    public async Task ARead_IsEndedBeforeItBegins_AndNeverInPlaceOfTheNext()
    {
        _opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        _opened.Screen.EndRead();
        string? before = await ReadLine();

        _keys.Press("one\r");
        string? one = await AskAndRead();
        _opened.Screen.EndRead();
        _keys.Press("two\r");
        string? two = await AskAndRead();

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Null);
            Assert.That(one, Is.EqualTo("one"));
            Assert.That(two, Is.EqualTo("two"));
        });
    }

    /// <summary>Closing the chat ends the read that waits, so nothing holds up its end.</summary>
    [Test]
    public async Task ClosingTheChat_EndsTheRead()
    {
        _opened.Screen.AskForMessage();
        var reading = ReadLine();
        _keys.WaitUntilAsked();

        LoggedScreen.OnAnotherThread(_opened.Screen.Dispose);

        Assert.That(await reading, Is.Null);
    }

    /// <summary>
    /// When the terminal is gone the input has ended, and nobody asks it for a key again, or a chat would go round for
    /// ever. On Linux it says so with a key that isn't one.
    /// </summary>
    [TestCase(false, TestName = "Gone: reading a key fails")]
    [TestCase(true, TestName = "Gone: a Ctrl+D that nobody pressed")]
    public async Task ATerminalThatIsGone_EndsTheInput(bool isSaid)
    {
        _opened.Screen.AskForMessage();
        var reading = ReadLine();
        _keys.Press("half");
        _keys.WaitUntilAsked();
        if (isSaid) _keys.HangUp();
        else _keys.Dispose();
        string? none = await reading;
        int asked = _keys.Asked;
        string? next = await AskAndRead();
        _opened.Screen.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(none, Is.Null);
            Assert.That(next, Is.Null);
            Assert.That(_keys.Asked, Is.EqualTo(asked));
            Assert.That(string.Concat(_opened.Terminal.ReadRows()), Does.Not.Contain("ChatLines()"),
                "its line was read here, though none came");
        });
    }

    /// <summary>
    /// Ctrl+D on an empty line ends the input, and in the middle of one it does nothing. A question then has no answer,
    /// which is never a yes.
    /// </summary>
    [Test]
    public async Task CtrlD_EndsTheInput_OnAnEmptyLineAlone()
    {
        _keys.Press("hel\u0004lo\r\u0004");
        string? line = await AskAndRead();
        string? atYou = await AskAndRead();
        _opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        var answering = ReadLine();
        _keys.WaitUntilAsked();
        _keys.Press("\u0004");
        string? atAQuestion = await answering;

        Assert.Multiple(() =>
        {
            Assert.That(line, Is.EqualTo("hello"));
            Assert.That(atYou, Is.Null);
            Assert.That(atAQuestion, Is.Null);
        });
    }

    /// <summary>One chat types at a time. The next one can once that has closed, in the same program too.</summary>
    [Test]
    public void ASecondChat_GetsTheTyping_OnceTheFirstHasClosed()
    {
        var way = new RichConsole(TextWriter.Null, 80);
        var beside = Lines.Open(way, _clock);

        _opened.Screen.Dispose();
        using var after = Lines.Open(way, _clock);

        Assert.Multiple(() =>
        {
            Assert.That(beside, Is.Null);
            Assert.That(after, Is.Not.Null);
        });
    }

    /// <summary>
    /// A program's reader that keeps .NET's own under the name .NET itself uses is still the program's, so nothing is
    /// put in front of it.
    /// </summary>
    [Test]
    public void AReaderThatKeepsNetsOwn_IsNotNetsOwn() =>
        Assert.That(KeyboardLines.IsNetsOwn(new LookalikeReader(Console.In)), Is.False);

    /// <summary>
    /// A question that is stopped before its read begins was not passed by, so a chat whose lines do come through here
    /// never warns.
    /// </summary>
    [Test]
    public async Task AfterAStoppedQuestion_NothingIsSaidAboutAPassedByLine()
    {
        _opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        _opened.Screen.EndRead();
        _keys.Press("hello\ragain\r");
        await AskAndRead();
        await AskAndRead();

        // Closing lets out whatever is held.
        _opened.Screen.Dispose();

        Assert.That(string.Concat(_opened.Terminal.ReadRows()), Does.Not.Contain("ChatLines()"));
    }

    /// <summary>Asks for a message and reads it.</summary>
    private Task<string?> AskAndRead()
    {
        _opened.Screen.AskForMessage();
        return ReadLine();
    }

    /// <summary>Reads a line for which Up is pressed first, then these.</summary>
    private Task<string?> PressUpAndRead(string typed)
    {
        var reading = ReadLine();
        _keys.WaitUntilAsked();
        _keys.Press(ConsoleKey.UpArrow);
        _keys.Press(typed);
        return reading;
    }

    /// <summary>
    /// Reads a line on a thread of its own, so the test goes on pressing keys. It fails when none comes.
    /// </summary>
    private Task<string?> ReadLine() => Task.Run(Lines.ReadLine).WaitAsync(FakeKeys.Patience);

    /// <summary>What stands on the screen once every key pressed was taken and drawn.</summary>
    private IReadOnlyList<string> ReadTyped()
    {
        _keys.WaitUntilAsked();
        _clock.Advance(PacedRows.Pace);
        return _opened.Terminal.ReadRowsWithCursor();
    }

    /// <summary>All that stands on a screen, as one text.</summary>
    private static string Join(LoggedScreen opened) => string.Concat(opened.Terminal.ReadRows());

    /// <summary>Plays a chat on a thread of its own, its lines from this reader.</summary>
    private Task Run(PayTools tools, TextReader input, params ChatMessage[] replies)
    {
        var chat = new ConsoleChat(Engine(tools, replies), _opened.Screen, input);
        return Task.Run(() => chat.RunAsync()).WaitAsync(FakeKeys.Patience);
    }

    /// <summary>A program's reader whose field has the name .NET gives its own.</summary>
    private sealed class LookalikeReader(TextReader input) : TextReader
    {
        /// <summary>The reader it reads from.</summary>
        private readonly TextReader _in = input;

        /// <inheritdoc/>
        public override string? ReadLine() => _in.ReadLine();
    }

    /// <summary>A program's reader that keeps each line it is given, and never lets a yes through.</summary>
    private sealed class RefusingReader(TextReader keyboard) : TextReader
    {
        /// <summary>Every line it was given.</summary>
        public List<string?> Given { get; } = [];

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            string? typed = keyboard.ReadLine();
            Given.Add(typed);
            return typed is "y" ? "n" : typed;
        }
    }
}
