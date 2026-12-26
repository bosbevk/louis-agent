using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using LouisAgent.Core.Agent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Screens.Rich.Typing;

/// <summary>
/// On the rich screen only what is typed after a question stands there answers it. What was typed before is gone, and
/// where no question comes it is the next message, as ever.
/// </summary>
[NonParallelizable]
public class EarlyKeysTests
{
    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>
    /// Whatever was typed before the question, a yes, a pasted text or half a line, the call waits for what is typed
    /// after it.
    /// </summary>
    [TestCase("y\n", "n\n", TestName = "Early: a yes, and then a no")]
    [TestCase("a\n", "n\n", TestName = "Early: a yes for the chat, and then a no")]
    [TestCase("y", "\n", TestName = "Early: a y with no Enter, and then Enter alone")]
    [TestCase("look at this\ny\ny\n", "n\n", TestName = "Early: a pasted text with a yes in it")]
    [TestCase("\n", "n\n", TestName = "Early: Enter alone, and then a no")]
    public async Task AYTypedBeforeTheQuestion_AnswersNothing(string early, string answer)
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var keyboard = new FakeKeyboard(terminal, "pay\n", answer, "exit\n");

        await ChatAsync(terminal, keyboard, keyboard, tools, WhileTyping(keyboard, early, Pay(5)), Says(Done));

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(terminal.Moments.Count(IsKeyThrownAway), Is.EqualTo(early.Length));
            Assert.That(terminal.ReadRows(), Does.Contain("    refused: you said no"));
        });
    }

    /// <summary>
    /// A yes typed while the question is still being drawn is as early: nobody has read the call yet.
    /// </summary>
    [Test]
    public async Task AYTypedWhileTheQuestionIsDrawn_AnswersNothing()
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var keyboard = new FakeKeyboard(terminal, "pay\n", "n\n", "exit\n");
        bool asks = false;
        terminal.Writing += () =>
        {
            // The first letter written after the model's call is the question's.
            if (!asks) return;
            asks = false;
            keyboard.Press("y\n");
        };

        await ChatAsync(terminal, keyboard, keyboard, tools, _ =>
        {
            asks = true;
            return Reply(Pay(5));
        }, Says(Done));

        Assert.That(tools.Paid, Is.Empty);
    }

    /// <summary>An early no is thrown away too, so the yes typed after the question is what counts.</summary>
    [Test]
    public async Task ANTypedBeforeTheQuestion_DoesntAnswerItEither()
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var keyboard = new FakeKeyboard(terminal, "pay\n", "y\n", "exit\n");

        await ChatAsync(terminal, keyboard, keyboard, tools, WhileTyping(keyboard, "n\n", Pay(5)), Says(Done));

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>
    /// Two lines typed or pasted at the first of two questions answer that one alone: the second line came before the
    /// second question.
    /// </summary>
    [Test]
    public async Task ASecondLineAtTheFirstQuestion_DoesntAnswerTheSecond()
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var keyboard = new FakeKeyboard(terminal, "pay both\n", "y\ny\n", "n\n", "exit\n");

        await ChatAsync(terminal, keyboard, keyboard, tools, _ => Reply(Pay(5), Pay(7)), Says(Done));

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>What is typed during a reply that asks nothing is the next message, and not a key is lost.</summary>
    [Test]
    public async Task WhatIsTyped_WhenNoQuestionComes_StillGoesToYou()
    {
        var terminal = new FakeTerminal(80);
        var keyboard = new FakeKeyboard(terminal, "hello\n", "exit\n");
        string? next = null;

        await ChatAsync(terminal, keyboard, keyboard, new PayTools(),
            WhileTyping(keyboard, "and then?\n", new TextContent("Hello.")),
            messages =>
            {
                next = messages[^1].Text;
                return Reply(new TextContent(Done));
            });

        Assert.Multiple(() =>
        {
            Assert.That(next, Is.EqualTo("and then?"));
            Assert.That(terminal.Moments.Any(IsKeyThrownAway), Is.False);
        });
    }

    /// <summary>
    /// The question stands there whole, then the early keys go, and then the program's reader is asked for one line.
    /// Nothing else looks at the keys.
    /// </summary>
    [Test]
    public async Task TheProgramsReader_IsAskedOnce_AfterEarlyKeysAreGone()
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var keyboard = new FakeKeyboard(terminal, "pay\n", "y\n", "exit\n");
        var own = new ProgramsReader(terminal, keyboard);

        await ChatAsync(terminal, keyboard, own, tools, WhileTyping(keyboard, "y\n", Pay(5)), Says(Done));

        string[] question =
        [
            "╭───────────────────╮",
            "│ waiting for a yes │",
            "│ Run Pay amount=5? │",
            "╰───────────────────╯",
            "  Pay? [y] yes, [a] yes for this chat, [n] no: "
        ];
        var asked = terminal.Moments.Skip(2).Take(4).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(terminal.Moments.Select(moment => moment.What), Is.EqualTo(new[]
            {
                ProgramsReader.Asked, FakeKeyboard.LineAsked,
                FakeKeyboard.KeyThrownAway, FakeKeyboard.KeyThrownAway, ProgramsReader.Asked, FakeKeyboard.LineAsked,
                ProgramsReader.Asked, FakeKeyboard.LineAsked
            }));
            foreach (var moment in asked)
                Assert.That(moment.Rows.TakeLast(question.Length), Is.EqualTo(question), moment.What);
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>
    /// A console with no keyboard, one that is gone or one that may not be read has no early keys, and the chat goes on
    /// and reads the answer.
    /// </summary>
    [Test]
    public async Task AKeyboardThatCantBeAsked_LeavesTheChatWorking([Values] bool isAsked,
        [Values(0, 1, 2)] int failure)
    {
        Exception[] failures =
            [new InvalidOperationException("no console"), new IOException("gone"), new UnauthorizedAccessException()];
        var broken = new EarlyKeys(() => isAsked ? throw failures[failure] : true, () => throw failures[failure]);
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);

        await ChatAsync(terminal, broken, new StringReader("pay\ny\nexit\n"), tools, _ => Reply(Pay(5)), Says(Done));

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
            Assert.That(terminal.ReadRows(), Has.Some.EqualTo(Done));
        });
    }

    /// <summary>
    /// A terminal that hung up says for ever that a key waits. That ends too, and a person can't type or paste as much.
    /// </summary>
    [Test]
    public void ATerminalThatIsGone_DoesntHoldTheChatForEver()
    {
        int taken = 0;
        var gone = new EarlyKeys(() => true, () =>
        {
            if (++taken > 10_000_000) Assert.Fail("it never ends");
        });

        gone.ThrowAway();

        Assert.That(taken, Is.GreaterThanOrEqualTo(1_000_000));
    }

    /// <summary>
    /// The same where the chat reads the keys itself: whatever was typed before the question, the call waits for what
    /// is typed after it.
    /// </summary>
    [TestCase("y\r", "n\r", TestName = "Early, key by key: a yes, and then a no")]
    [TestCase("y", "\r", TestName = "Early, key by key: a y with no Enter, and then Enter alone")]
    [TestCase("look at this\r\ny\r\n", "n\r", TestName = "Early, key by key: a pasted text with a yes in it")]
    public async Task WhereTheChatReadsTheKeys_AYTypedBeforeTheQuestion_AnswersNothing(string early, string answer)
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        var tools = new PayTools();
        var chat = new ConsoleChat(Engine(tools, _ =>
        {
            keys.Press(early);
            return Reply(Pay(5));
        }, Says(Done)), opened.Screen, opened.Lines);

        var running = Task.Run(() => chat.RunAsync()).WaitAsync(FakeKeys.Patience);
        foreach (string typed in new[] { "pay\r", answer, "exit\r" })
        {
            keys.WaitUntilAsked();
            keys.Press(typed);
        }

        await running;

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(keys.ThrownAway, Is.EqualTo(early.Length));
            Assert.That(opened.Terminal.ReadRows(), Does.Contain("    refused: you said no"));
        });
    }

    /// <summary>
    /// After a read was ended the chat still waits for a key. One that was taken before the question stood, and is
    /// handed over only after, answers nothing, and neither does what was typed with it.
    /// </summary>
    [Test]
    public async Task AKeyTakenBeforeTheQuestion_AndHandedOverAfterIt_AnswersNothing()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        await EndReadAtYou(opened, keys);
        // The test goes on elsewhere, or it would hold up the very thread it waits for.
        var stands = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        keys.BeforeHandingOver = () =>
        {
            ShowQuestion(opened);
            stands.SetResult();
        };

        keys.Press("y\r");
        await stands.Task.WaitAsync(FakeKeys.Patience);
        var answering = ReadLine(opened);
        keys.WaitUntilAsked();
        keys.Press("n\r");

        Assert.That(await answering, Is.EqualTo("n"));
    }

    /// <summary>
    /// A key that nobody had asked for any more, and that still lay there when the question came, is no answer either.
    /// </summary>
    [Test]
    public async Task AKeyThatLayThere_AsTheQuestionCame_AnswersNothing()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        await EndReadAtYou(opened, keys);
        var taken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        keys.BeforeHandingOver = taken.SetResult;

        keys.Press("y");
        await taken.Task.WaitAsync(FakeKeys.Patience);
        ShowQuestion(opened);
        var answering = ReadLine(opened);
        keys.WaitUntilAsked();
        keys.Press("\r");

        Assert.That(await answering, Is.Empty);
    }

    /// <summary>
    /// The key the chat has waited for since before the question isn't an answer either, though it is typed after:
    /// nobody can tell the two apart, and a lost no is better than a yes that wasn't one.
    /// </summary>
    [Test]
    public async Task AKeyWaitedForSinceBeforeTheQuestion_IsNoAnswer()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        await EndReadAtYou(opened, keys);
        ShowQuestion(opened);

        var answering = ReadLine(opened);
        keys.Press("y");
        keys.WaitUntilAsked();
        keys.Press("\r");

        Assert.That(await answering, Is.Empty);
    }

    /// <summary>A question that was stopped before a key came takes none from the next message.</summary>
    [Test]
    public async Task AfterAStoppedQuestion_EveryKeyGoesToYou()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        await EndReadAtYou(opened, keys);
        ShowQuestion(opened);
        opened.Screen.EndRead();
        opened.Screen.AskForMessage();

        keys.Press("hello\r");

        Assert.That(await ReadLine(opened), Is.EqualTo("hello"));
    }

    /// <summary>
    /// A program's reader may read ahead, so a line can be half typed already when a question comes. It is thrown away
    /// and leaves the screen, and the same read goes on with the question and nothing typed.
    /// </summary>
    [TestCase("n", TestName = "Under way: a y, and then a no")]
    [TestCase("\r", TestName = "Under way: a y, and then Enter alone")]
    public async Task AReadUnderWay_StartsOver_AtTheQuestion(string first)
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        var reading = ReadAhead(opened, keys, "y");

        ShowQuestion(opened);
        // The chat has waited for this one since before the question, so it is lost.
        keys.Press(first);
        keys.WaitUntilAsked();
        string[] rows = [.. opened.Terminal.ReadRows()];
        keys.Press("\r");
        string? answer = await reading;

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.Empty);
            Assert.That(rows, Has.None.EqualTo("y"));
            Assert.That(rows[^1], Is.EqualTo("  Pay? [y] yes, [a] yes for this chat, [n] no: "));
        });
    }

    /// <summary>
    /// The Enter that would have finished that line comes while the question is drawn. The line is no answer all the
    /// same, and the read goes on.
    /// </summary>
    [Test]
    public async Task AnEnterWhileTheQuestionIsDrawn_FinishesNothing()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        var reading = ReadAhead(opened, keys, "y");
        bool isPressed = false;
        opened.Terminal.Writing += () =>
        {
            if (isPressed) return;
            isPressed = true;
            keys.Press("\r");
            keys.WaitUntilAsked();
        };

        ShowQuestion(opened);
        keys.Press("n");
        keys.WaitUntilAsked();
        keys.Press("\r");

        Assert.That(await reading, Is.Empty);
    }

    /// <summary>A stop at the question ends the read that was under way before it too.</summary>
    [Test]
    public async Task AReadUnderWay_IsEndedByAStopAtTheQuestion()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        var reading = ReadAhead(opened, keys, "y");

        ShowQuestion(opened);
        opened.Screen.EndRead();

        Assert.That(await reading, Is.Null);
    }

    /// <summary>
    /// Where no question comes, a half-typed line stays what it was: when a log line comes above it, and when the chat
    /// only then asks for the message.
    /// </summary>
    [Test]
    public async Task AReadUnderWay_AtYou_KeepsWhatIsTyped([Values] bool isAhead)
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        if (!isAhead) opened.Screen.AskForMessage();
        var reading = ReadAhead(opened, keys, "hel");

        if (isAhead) opened.Screen.AskForMessage();
        else LoggedScreen.Log("[INFO] one");
        keys.Press("lo\r");

        Assert.That(await reading, Is.EqualTo("hello"));
    }

    /// <summary>Has a read begin and these keys typed in it, and gives the read, which still waits.</summary>
    private static Task<string?> ReadAhead(LoggedScreen opened, FakeKeys keys, string typed)
    {
        var reading = ReadLine(opened);
        keys.Press(typed);
        keys.WaitUntilAsked();
        return reading;
    }

    /// <summary>Asks for a message and ends the read, which leaves the chat waiting for a key.</summary>
    private static async Task EndReadAtYou(LoggedScreen opened, FakeKeys keys)
    {
        opened.Screen.AskForMessage();
        var ended = ReadLine(opened);
        keys.WaitUntilAsked();
        opened.Screen.EndRead();
        Assert.That(await ended, Is.Null);
    }

    /// <summary>Puts a call to the person.</summary>
    private static void ShowQuestion(LoggedScreen opened) =>
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);

    /// <summary>Reads a line on a thread of its own, and fails the test when none comes.</summary>
    private static Task<string?> ReadLine(LoggedScreen opened) =>
        Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);

    /// <summary>The note says a key was thrown away.</summary>
    private static bool IsKeyThrownAway(Moment moment) => moment.What == FakeKeyboard.KeyThrownAway;

    /// <summary>A reply the person types these keys during, before any of it shows.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> WhileTyping(FakeKeyboard keyboard, string keys,
        AIContent content) => _ =>
    {
        keyboard.Press(keys);
        return Reply(content);
    };

    /// <summary>A reply in words.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says(string text) => _ => Reply(new TextContent(text));

    /// <summary>One reply of the model's.</summary>
    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A call to pay the amount, which the person is asked about.</summary>
    private static FunctionCallContent Pay(int amount) => new($"{Guid.NewGuid():N}", nameof(PayTools.Pay),
        new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>Plays a chat on the rich screen, its lines and its early keys from the same keyboard.</summary>
    private static Task ChatAsync(FakeTerminal terminal, FakeKeyboard keyboard, TextReader input, PayTools tools,
        params Func<IList<ChatMessage>, ChatResponse>[] replies) =>
        ChatAsync(terminal, keyboard.OpenEarlyKeys(), input, tools, replies);

    /// <summary>The same with any early keys.</summary>
    private static Task ChatAsync(FakeTerminal terminal, EarlyKeys keys, TextReader input, PayTools tools,
        params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        var screen = new RichScreen(new RichConsole(terminal, 80), new FakeTimeProvider(), terminal: null, keys);
        return new ConsoleChat(Engine(tools, replies), screen, input).RunAsync();
    }

    /// <summary>An engine that asks before it pays, its model giving these replies in turn.</summary>
    private static AgentEngine Engine(PayTools tools, params Func<IList<ChatMessage>, ChatResponse>[] replies) =>
        PayScript.On(new FakeChatClient(replies), tools);

    /// <summary>A reader a program put in front of the keyboard, which notes everything it is asked.</summary>
    private sealed class ProgramsReader(FakeTerminal terminal, TextReader keyboard) : TextReader
    {
        /// <summary>Noted when it is asked for a line.</summary>
        public const string Asked = "the program's reader is asked for a line";

        /// <summary>Noted when it is asked for anything else.</summary>
        private const string LookedAt = "the program's reader is looked at";

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            terminal.Note(Asked);
            return keyboard.ReadLine();
        }

        /// <inheritdoc/>
        public override int Peek()
        {
            terminal.Note(LookedAt);
            return keyboard.Peek();
        }

        /// <inheritdoc/>
        public override int Read()
        {
            terminal.Note(LookedAt);
            return keyboard.Read();
        }
    }
}
