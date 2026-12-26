using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Screens.Rich.Typing;

/// <summary>
/// The program's input stays a reader like any other, whichever way it is read: with no chat open each read is the
/// console's own, and in an open one each gets what the person types.
/// </summary>
[NonParallelizable]
public class ReaderMembersTests
{
    /// <summary>What the console's own reader has.</summary>
    private const string Text = "one\ntwo\nthree";

    /// <summary>
    /// Every way to read a reader, each telling what it got. The ones that are missing here end in one of these.
    /// </summary>
    private static readonly Dictionary<string, Func<TextReader, Task<string?>>> Ways = new()
    {
        ["a line"] = reader => Task.FromResult(reader.ReadLine()),
        ["a line, not waiting for it"] = reader => reader.ReadLineAsync(),
        ["a character"] = reader => Task.FromResult<string?>(((char)reader.Read()).ToString()),
        ["a look at the next"] = reader => Task.FromResult<string?>(((char)reader.Peek()).ToString()),
        ["some characters"] = reader =>
        {
            char[] read = new char[4];
            return Task.FromResult<string?>(new string(read, 0, reader.Read(read, 0, read.Length)));
        },
        ["a block"] = reader =>
        {
            char[] read = new char[6];
            return Task.FromResult<string?>(new string(read, 0, reader.ReadBlock(read)));
        },
        ["all of it"] = reader => Task.FromResult<string?>(reader.ReadToEnd()),
        ["all of it, not waiting for it"] = async reader => await reader.ReadToEndAsync()
    };

    /// <summary>The names of the ways, for a test each.</summary>
    private static IEnumerable<string> Names => Ways.Keys;

    /// <summary>
    /// Before a chat is open and after it has closed every read is the console's own reader's, and no key is asked for.
    /// </summary>
    [Test]
    public async Task WithNoChatOpen_EachRead_IsTheConsolesOwn([ValueSource(nameof(Names))] string way,
        [Values] bool isAfterAChat)
    {
        using var keys = new FakeKeys();
        var lines = new KeyboardLines(new StringReader(Text), keys.OpenKeyboard());
        if (isAfterAChat) lines.Open(new RichConsole(TextWriter.Null, 80), new FakeTimeProvider())!.Dispose();

        string? got = await Ways[way](lines).WaitAsync(FakeKeys.Patience);
        string? own = await Ways[way](new StringReader(Text));

        Assert.Multiple(() =>
        {
            Assert.That(got, Is.EqualTo(own));
            Assert.That(keys.Asked, Is.Zero);
        });
    }

    /// <summary>
    /// In an open chat a read of characters gets those of the line that is typed, with its line break, and stops there.
    /// The rest of a line is what the next read gets, whichever kind that is.
    /// </summary>
    [Test]
    public async Task InAnOpenChat_CharactersComeLineByLine()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        var lines = opened.Lines!;
        opened.Screen.AskForMessage();
        int nothingYet = lines.Peek();
        keys.Press("hello\ragain\r");

        char[] read = new char[80];
        int first = await Read(() => lines.Read());
        int next = lines.Peek();
        int rest = await Read(() => lines.Read(read, 1, 79));
        opened.Screen.AskForMessage();
        int a = await Read(() => lines.Read());
        string? line = lines.ReadLine();

        Assert.Multiple(() =>
        {
            Assert.That(nothingYet, Is.EqualTo(-1), "a look never waits");
            Assert.That((char)first, Is.EqualTo('h'));
            Assert.That((char)next, Is.EqualTo('e'));
            Assert.That(new string(read, 1, rest), Is.EqualTo($"ello{Environment.NewLine}"));
            Assert.That($"{(char)a}{line}", Is.EqualTo("again"));
        });
    }

    /// <summary>All of the input is all that is typed until the person ends it.</summary>
    [Test]
    public async Task InAnOpenChat_AllOfTheInput_EndsWithCtrlD()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        opened.Screen.AskForMessage();
        keys.Press("one\rtwo\r\u0004");

        string all = await Read(opened.Lines!.ReadToEnd);

        Assert.That(all, Is.EqualTo($"one{Environment.NewLine}two{Environment.NewLine}"));
    }

    /// <summary>
    /// A program that read only the start of a line left the rest. It was typed before the question, so it answers
    /// nothing.
    /// </summary>
    [Test]
    public async Task TheRestOfALine_DoesntAnswerAQuestion()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        var lines = opened.Lines!;
        opened.Screen.AskForMessage();
        keys.Press("xy\r");
        await Read(() => lines.Read());

        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        var answering = Read(lines.ReadLine);
        keys.WaitUntilAsked();
        keys.Press("n\r");

        Assert.That(await answering, Is.EqualTo("n"));
    }

    /// <summary>Reads on a thread of its own, and fails the test when nothing comes.</summary>
    private static Task<T> Read<T>(Func<T> read) => Task.Run(read).WaitAsync(FakeKeys.Patience);
}
