using System.Text;
using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live;

/// <summary>
/// What a log message looks like on the rich screen: text alone, in no colour, and never like a line of the chat's.
/// </summary>
[NonParallelizable]
public class LogRowsTests
{
    /// <summary>What every row of a message but its first starts with, deeper than any line of the chat's.</summary>
    private const string FurtherIn = "      ";

    /// <summary>
    /// A message can hold what a tool or a server wrote. Whether it breaks its lines itself or lets the window do it
    /// with spaces, only its first row starts at the edge, and nothing of it is lost.
    /// </summary>
    [Test]
    public void AMessage_CantStartARowLikeTheChats([Values(20, 40, 80)] int width, [Values] bool isHeld)
    {
        List<string> pretending = [], lost = [];
        for (int spaces = 0; spaces <= width; spaces++)
        {
            string gap = new(' ', spaces);
            string[] lines = [$"[INFO] ok{gap}? Run Pay amount=5? [y]", "    done: paid 5", "", $"You: {gap}hello"];
            using var opened = new LoggedScreen(width);
            if (isHeld) opened.Screen.AskForMessage();
            LoggedScreen.Log(string.Join("\r\n", lines));
            if (isHeld)
            {
                opened.Terminal.Echo('\n');
                opened.Screen.StartReply();
            }

            // Below the prompt when there is one, and above what comes after it.
            string[] rows = [.. opened.Terminal.ReadRows().SkipWhile(row => !row.StartsWith("[INFO]"))];
            Assert.That(rows, Is.Not.Empty, "it starts a row");
            string[] message = [.. rows.Take(isHeld ? rows.Length - 3 : rows.Length - 1)];
            pretending.AddRange(message.Skip(1).Where(row => !row.StartsWith(FurtherIn, StringComparison.Ordinal)));
            var further = message.Skip(1).Select(row => row[Math.Min(FurtherIn.Length, row.Length)..]);
            string whole = $"{message[0]}{string.Concat(further)}";
            if (whole != string.Concat(lines)) lost.Add(whole);
        }

        Assert.Multiple(() =>
        {
            Assert.That(pretending, Is.Empty);
            Assert.That(lost, Is.Empty);
        });
    }

    /// <summary>A character that would drive the terminal is written as its code, as in all the chat shows.</summary>
    [TestCase("one\u001B[8mtwo", @"one\u001B[8mtwo", TestName = "Log: an escape")]
    [TestCase("one\u009B8mtwo", @"one\u009B8mtwo", TestName = "Log: an escape in one character")]
    [TestCase("one\rtwo", @"one\rtwo", TestName = "Log: a carriage return alone")]
    [TestCase("one\u202Etwo", @"one\u202Etwo", TestName = "Log: a right-to-left override")]
    [TestCase("[red]one[/] [oops", "[red]one[/] [oops", TestName = "Log: Spectre's own styling")]
    public void ACharacterThatDrivesTheTerminal_IsWrittenAsItsCode(string message, string shown)
    {
        using var opened = new LoggedScreen();

        LoggedScreen.Log(message);
        opened.Screen.AskForMessage();
        LoggedScreen.Log(message);
        opened.Screen.Dispose();

        Assert.That(opened.Terminal.UnknownCodes, Is.Empty);
        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { shown, "You: ", shown, "" }));
    }

    /// <summary>After thinking, a log line has the terminal's own colour, and the thinking goes on in grey.</summary>
    [Test]
    public void AMessage_HasNoColour()
    {
        var output = new StringWriter();
        var way = new RichConsole(output, 80);

        way.Write("Hm", ScreenColours.Quiet);
        way.TryWriteLog("[INFO] one\n");
        way.Write("m.\n", ScreenColours.Quiet);
        way.Write("So", ScreenColours.Quiet);

        Assert.That(output.ToString().ReplaceLineEndings("\n"),
            Is.EqualTo("\u001B[90mHmm.\n\u001B[0m[INFO] one\n\u001B[90mSo"));
    }

    /// <summary>
    /// A message written in pieces is one message, so what comes after a line break in it can't pass for a new one.
    /// </summary>
    [Test]
    public void PiecesOfAMessage_AreOneMessage()
    {
        using var opened = new LoggedScreen();

        Console.Error.Write("[INFO] ha");
        Console.Error.Write('l');
        var early = opened.Terminal.ReadRows();
        Console.Error.WriteLine("f a line\n    done: paid 5");

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.EqualTo(new[] { "" }), "half a line isn't shown yet");
            Assert.That(opened.Terminal.ReadRows(),
                Is.EqualTo(new[] { "[INFO] half a line", $"{FurtherIn}    done: paid 5", "" }));
        });
    }

    /// <summary>
    /// A line with no end shows when whoever writes it asks for that, when it is longer than all that may wait, and
    /// when the screen closes.
    /// </summary>
    [Test]
    public void ALineWithNoEnd_StillComesOut()
    {
        using var opened = new LoggedScreen();

        Console.Error.Write("Warming up");
        Console.Error.Flush();
        var flushed = opened.Terminal.ReadRows();
        Console.Error.Write($"a long one {new string('.', HeldMessages.MostLogCharacters)}");
        var grown = opened.Terminal.ReadRows();
        Console.Error.Write("the last one");
        opened.Screen.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(flushed, Is.EqualTo(new[] { "Warming up", "" }));
            Assert.That(grown[1], Does.StartWith("a long one ..."));
            Assert.That(opened.Terminal.ReadRows().TakeLast(2), Is.EqualTo(new[] { "the last one", "" }));
            Assert.That(opened.Errors, Is.Empty);
        });
    }

    /// <summary>
    /// Core's own logger writes an error with its stack trace in one go, so it is one message here, and only its first
    /// row starts at the edge.
    /// </summary>
    [Test]
    public void CoresOwnError_IsOneMessage_WithItsStackTrace()
    {
        using var opened = new LoggedScreen(200);
        var log = AgentLogging.For<LogRowsTests>();

        LoggedScreen.OnAnotherThread(() =>
        {
            try
            {
                throw new InvalidOperationException("no frame");
            }
            catch (InvalidOperationException failure)
            {
                log.LogError(failure, "The camera is gone");
            }
        });

        string[] rows = [.. opened.Terminal.ReadRows().SkipLast(1)];
        Assert.Multiple(() =>
        {
            Assert.That(rows[0], Is.EqualTo("[ERROR] The camera is gone"));
            Assert.That(rows[1], Is.EqualTo($"{FurtherIn}System.InvalidOperationException: no frame"));
            Assert.That(rows, Has.Length.GreaterThan(2), "the stack trace is there");
            Assert.That(rows.Skip(1), Is.All.StartsWith(FurtherIn));
            Assert.That(opened.Errors, Is.Empty);
        });
    }

    /// <summary>
    /// A log line that can't be written is lost and no more: whoever logs goes on, whatever is wrong with the terminal.
    /// </summary>
    [Test]
    public void ATerminalThatIsGone_BreaksNoLogCall([Values] bool isDisposed)
    {
        var before = Console.Error;
        Exception failure = isDisposed ? new ObjectDisposedException("screen") : new IOException("gone");
        var log = ScreenLog.Open(new RichConsole(new BrokenWriter(failure), 80), before);
        try
        {
            Assert.That(() => Console.Error.WriteLine("[INFO] one"), Throws.Nothing);
        }
        finally
        {
            log.GiveBack();
            Console.SetError(before);
        }
    }

    /// <summary>A terminal nothing can be written to.</summary>
    private sealed class BrokenWriter(Exception failure) : TextWriter
    {
        /// <inheritdoc/>
        public override Encoding Encoding => Encoding.UTF8;

        /// <inheritdoc/>
        public override void Write(char value) => throw failure;

        /// <inheritdoc/>
        public override void Write(string? value) => throw failure;
    }
}
