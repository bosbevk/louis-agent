using System.Text;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Hosting;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// The rich chat gives the terminal back as it was, however it ends: its colour, and what was set on it for the chat.
/// </summary>
[NonParallelizable]
public class ScreenClosingTests
{
    /// <summary>Puts the terminal's colour back to normal.</summary>
    private const string Normal = "\u001B[0m";

    /// <summary>What the console was before the test.</summary>
    private (TextWriter Output, TextReader Input, Encoding Encoding) _before;

    /// <summary>What a chat on the console writes.</summary>
    private StringWriter _written = null!;

    /// <summary>A console that writes Western letters alone, as an old Windows one does.</summary>
    [SetUp]
    public void OpenConsole()
    {
        _before = (Console.Out, Console.In, Console.OutputEncoding);
        _written = new StringWriter();
        Console.SetOut(_written);
        Console.OutputEncoding = Encoding.Latin1;
    }

    /// <summary>Puts the test run's own console back.</summary>
    [TearDown]
    public void PutConsoleBack()
    {
        Console.OutputEncoding = _before.Encoding;
        Console.SetOut(_before.Output);
        Console.SetIn(_before.Input);
        _written.Dispose();
    }

    /// <summary>
    /// While it is open every letter can be written, and the reader a program put in front stays where it is.
    /// </summary>
    [Test]
    public void WhileItIsOpen_TheOutputIsUtf8_AndTheReaderIsTheSame()
    {
        Console.SetIn(new StringReader("typed"));
        var reader = Console.In;

        using (ChatScreens.Open(Terminals.Rich))
        {
            Assert.That(Console.OutputEncoding, Is.InstanceOf<UTF8Encoding>());
            Assert.That(Console.In, Is.SameAs(reader));
        }

        Assert.That(Console.OutputEncoding, Is.EqualTo(Encoding.Latin1));
    }

    /// <summary>
    /// An encoding that can write every letter is the program's own choice, and stays. So does the one of a terminal
    /// that wouldn't follow the switch, since it would show the wrong letters.
    /// </summary>
    [TestCase("utf-16", true, TestName = "Encoding left alone: it writes every letter")]
    [TestCase("iso-8859-1", false, TestName = "Encoding left alone: the terminal wouldn't follow")]
    public void AnEncodingNotToSwitch_IsLeftAlone(string encoding, bool takesEncoding)
    {
        Console.OutputEncoding = Encoding.GetEncoding(encoding);

        using (ChatScreens.Open(Terminals.Rich with { TakesEncoding = takesEncoding }))
            Assert.That(Console.OutputEncoding.WebName, Is.EqualTo(encoding));
    }

    /// <summary>
    /// Ctrl+C at the prompt ends the program before anything after the chat can run, so the terminal is put back while
    /// it is still being handled. Nothing more is asked or answered then, even when something else keeps the program
    /// alive.
    /// </summary>
    [Test]
    public async Task CtrlCAtYou_ClosesTheScreen()
    {
        ConsoleChat? chat = null;
        string before = "", after = "", open = "", closed = "";
        bool goesOn = true;
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Never said.")));
        var input = new PressedAtTheFirstRead(() =>
        {
            (before, open) = (_written.ToString(), Console.OutputEncoding.WebName);
            goesOn = chat!.OnCtrlC();
            (after, closed) = (_written.ToString(), Console.OutputEncoding.WebName);
        });
        chat = new ConsoleChat(Engine(model), ChatScreens.Open(Terminals.Rich), input);

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.False, "the program is left to end");
            Assert.That(open, Is.EqualTo(Encoding.UTF8.WebName));
            Assert.That(closed, Is.EqualTo(Encoding.Latin1.WebName), "put back by then");
            Assert.That(after, Is.EqualTo($"{before}{Normal}"));
            Assert.That(_written.ToString(), Is.EqualTo(after), "nothing is written after it");
            Assert.That(model.Requests, Is.Empty, "the line typed after it is no message");
        });
    }

    /// <summary>Ctrl+C during a reply stops the reply alone, so the screen stays open for the next message.</summary>
    [Test]
    public async Task CtrlCDuringAReply_LeavesTheScreenOpen()
    {
        ConsoleChat? chat = null;
        var written = new StringWriter();
        var terminal = new CountedTerminal();
        bool goesOn = false;
        int? putBack = null;
        var model = new FakeChatClient(_ =>
        {
            goesOn = chat!.OnCtrlC();
            throw new OperationCanceledException();
        }, _ =>
        {
            putBack = terminal.TimesPutBack;
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Melktert"));
        });
        chat = new ConsoleChat(Engine(model), Open(written, terminal), new StringReader("hello\nagain\nexit\n"));

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.True);
            Assert.That(putBack, Is.Zero, "still open while the next message has its reply");
            Assert.That(written.ToString(), Does.Contain("[stopped]").And.Contain("Melktert"));
        });
    }

    /// <summary>
    /// However a run ends, the last thing the terminal is told is to go back to its own colour, and it writes in the
    /// encoding it had.
    /// </summary>
    [TestCase("exit", "dotnet", $"You: {Normal}{Normal}", TestName = "Closing: the person leaves")]
    [TestCase("", "dotnet", $"You: {Normal}{Normal}", TestName = "Closing: the input ends")]
    [TestCase("exit", "no-such-toolset", Normal, TestName = "Closing: the chat never opens")]
    public async Task HoweverARunEnds_TheTerminalIsPutBack(string typed, string toolset, string end)
    {
        var program = new TerminalProgram(typed);
        string during = "";

        try
        {
            await program.RunAsync(host =>
            {
                host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted
                    .Register(() => during = Console.OutputEncoding.WebName);
                return CliHost.RunCliAsync(host, [], [toolset], opening: null, look: null, Terminals.Rich);
            });
        }
        catch (ToolsetException)
        {
            // The chat that never opened says why, which NamedToolsetsTests holds.
        }

        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(Encoding.UTF8.WebName));
            Assert.That(program.Output, Does.EndWith(end));
            Assert.That(Console.OutputEncoding, Is.EqualTo(Encoding.Latin1));
        });
    }

    /// <summary>
    /// The chat gives the terminal back as it ends, before its host stops: a Ctrl+C while the host is still busy
    /// stopping ends the program, and nothing would put the terminal back after that.
    /// </summary>
    [Test]
    public async Task AChatThatEnds_PutsTheTerminalBack_BeforeItsHostStops()
    {
        var program = new TerminalProgram("exit");
        string stopping = "";

        await program.RunAsync(host =>
        {
            host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping
                .Register(() => stopping = Console.OutputEncoding.WebName);
            return CliHost.RunCliAsync(host, [], [], opening: null, look: null, Terminals.Rich);
        });

        Assert.That(stopping, Is.EqualTo(Encoding.Latin1.WebName));
    }

    /// <summary>A colour that is still on is turned off, and nothing is written once the screen is closed.</summary>
    [Test]
    public void AColourStillOn_IsTurnedOff_AndNothingComesAfter()
    {
        var written = new StringWriter();
        var screen = Open(written, new CountedTerminal());
        screen.ShowThinking("Hm");

        screen.Dispose();
        screen.ShowAnswer("late");

        Assert.That(written.ToString(), Is.EqualTo($"\u001B[36mThinking\n{Normal}\u001B[90mHm{Normal}"));
    }

    /// <summary>Closing it again does nothing, so what the program has set since then stays.</summary>
    [Test]
    public void ClosedTwice_ItIsPutBackOnce()
    {
        var written = new StringWriter();
        var terminal = new CountedTerminal();
        var screen = Open(written, terminal);

        screen.Dispose();
        screen.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(written.ToString(), Is.EqualTo(Normal));
            Assert.That(terminal.TimesPutBack, Is.EqualTo(1));
        });
    }

    /// <summary>A terminal that is gone can't be told anything, and the rest is put back all the same.</summary>
    [Test]
    public void AfterAWriteThatFailed_TheRestIsStillPutBack()
    {
        var terminal = new CountedTerminal();
        var screen = Open(new GoneWriter(), terminal);

        Assert.Multiple(() =>
        {
            Assert.That(() => screen.ShowThinking("Hm"), Throws.TypeOf<IOException>());
            Assert.That(screen.Dispose, Throws.Nothing);
            Assert.That(terminal.TimesPutBack, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A Windows console is told to obey the colour codes, and to go on starting a new line at its left edge, which a
    /// model's line breaks need.
    /// </summary>
    [TestCase(0x3u, 0x7u, TestName = "Mode: an old console")]
    [TestCase(0xFu, 0x7u, TestName = "Mode: a line break that only goes down")]
    [TestCase(0x17u, 0x17u, TestName = "Mode: nothing to change")]
    public void AWindowsConsole_ObeysTheCodes_AndStartsLinesAtTheLeft(uint before, uint open) =>
        Assert.That(ConsoleMode.AddCodes(before), Is.EqualTo(open));

    /// <summary>The rich screen on this writer, with something set on its terminal.</summary>
    private static RichScreen Open(TextWriter output, CountedTerminal terminal) =>
        new(new RichConsole(output, 200), terminal);

    /// <summary>An engine on this model, with no tools.</summary>
    private static AgentEngine Engine(IChatClient model) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>What was set on a terminal, and how often it was put back.</summary>
    private sealed class CountedTerminal : IDisposable
    {
        /// <summary>How often it was put back.</summary>
        public int TimesPutBack { get; private set; }

        /// <inheritdoc/>
        public void Dispose() => TimesPutBack++;
    }

    /// <summary>Someone who presses Ctrl+C at the first prompt, after which a line still comes in.</summary>
    private sealed class PressedAtTheFirstRead(Action press) : TextReader
    {
        /// <summary>How many lines were asked for.</summary>
        private int _reads;

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            if (++_reads > 1) return null;
            press();
            return "hello";
        }
    }

    /// <summary>A terminal whose window was closed.</summary>
    private sealed class GoneWriter : TextWriter
    {
        /// <inheritdoc/>
        public override Encoding Encoding => Encoding.UTF8;

        /// <inheritdoc/>
        public override void Write(char value) => throw new IOException("gone");

        /// <inheritdoc/>
        public override void Write(string? value) => throw new IOException("gone");
    }
}
