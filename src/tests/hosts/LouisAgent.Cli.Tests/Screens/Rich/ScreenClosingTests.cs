using System.Text;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Hosting;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// The rich chat gives the terminal back as it was, however it ends: its colour, and what was set on it for the chat.
/// </summary>
[NonParallelizable]
public class ScreenClosingTests
{
    /// <summary>Puts the terminal's colour back to normal.</summary>
    private const string Normal = "\u001B[0m";

    /// <summary>
    /// Ctrl+C at the prompt ends the program before anything after the chat can run, so the terminal is put back while
    /// it is still being handled. Nothing more is asked or answered then, even when something else keeps the program
    /// alive.
    /// </summary>
    [Test]
    public async Task CtrlCAtYou_ClosesTheScreen()
    {
        ConsoleChat? chat = null;
        var written = new StringWriter();
        var terminal = new CountedTerminal();
        string before = "", after = "";
        int putBack = 0;
        bool goesOn = true;
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Never said.")));
        var input = new PressedAtTheFirstRead(() =>
        {
            before = written.ToString();
            goesOn = chat!.OnCtrlC();
            after = written.ToString();
            putBack = terminal.TimesPutBack;
        });
        chat = new ConsoleChat(Engine(model), Open(written, terminal), input);

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.False, "the program is left to end");
            Assert.That(putBack, Is.EqualTo(1), "put back by then");
            Assert.That(after, Is.EqualTo($"{before}{Normal}"));
            Assert.That(written.ToString(), Is.EqualTo(after), "nothing is written after it");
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
        var model = new FakeChatClient(_ =>
        {
            goesOn = chat!.OnCtrlC();
            throw new OperationCanceledException();
        });
        chat = new ConsoleChat(Engine(model), Open(written, terminal), new StringReader("hello\nexit\n"));

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(goesOn, Is.True);
            Assert.That(terminal.TimesPutBack, Is.Zero);
            Assert.That(written.ToString(), Does.Contain("[stopped]"));
        });
    }

    /// <summary>However a run ends, the last thing the terminal is told is to go back to its own colour.</summary>
    [TestCase("exit", "dotnet", $"You: {Normal}{Normal}", TestName = "Closing: the person leaves")]
    [TestCase("", "dotnet", $"You: {Normal}{Normal}", TestName = "Closing: the input ends")]
    [TestCase("exit", "no-such-toolset", Normal, TestName = "Closing: the chat never opens")]
    public async Task HoweverARunEnds_TheColourIsPutBack(string typed, string toolset, string end)
    {
        var program = new TerminalProgram(typed);
        var rich = new TerminalFacts
        {
            IsChat = true,
            IsInputTerminal = true,
            IsOutputTerminal = true,
            ShowsColour = true,
            IsColourRefused = false
        };

        try
        {
            await program.RunAsync(host => CliHost.RunCliAsync(host, [], [toolset], opening: null, rich));
        }
        catch (ToolsetException)
        {
            // The chat that never opened says why, which NamedToolsetsTests holds.
        }

        Assert.That(program.Output, Does.EndWith(end));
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

        Assert.That(written.ToString(), Is.EqualTo($"\u001B[90mHm{Normal}"));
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
