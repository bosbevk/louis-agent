using System.Reflection;
using System.Text;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Choices;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Tests.Hosting;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// The rich chat shows the same chat in colour. The colours are the chat's own, and stay off whatever the person has to
/// read before a yes and off what they type.
/// </summary>
[NonParallelizable]
public class RichReplyTests
{
    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>The one way in that shows its text only after a while, and takes it off the screen again.</summary>
    private const string Waiting = "ShowWaiting(IReadOnlyList`1)";

    /// <summary>
    /// Every way a screen can be handed a text, named as <see cref="Describe"/> names it, so each is attacked below. A
    /// welcome takes five texts, and each is a place of its own.
    /// </summary>
    private static readonly Dictionary<string, Action<IChatScreen, string>> Places = new()
    {
        ["ShowWelcome(CliLook, String): the name"] = (screen, text) =>
        {
            var named = new CliLook { Name = text };
            ShowWelcome(screen, named);
        },
        ["ShowWelcome(CliLook, String): what a row is about"] = (screen, text) =>
            ShowWelcome(screen, Row(new CliStatus(text, "ok"))),
        ["ShowWelcome(CliLook, String): a row's word"] = (screen, text) =>
        {
            var coloured = new CliStatus("Camera", text) { Level = CliStatusLevel.Good };
            ShowWelcome(screen, Row(coloured));
        },
        ["ShowWelcome(CliLook, String): a row's note"] = (screen, text) =>
        {
            var noted = new CliStatus("Camera", "ok") { Note = text };
            ShowWelcome(screen, Row(noted));
        },
        ["ShowWelcome(CliLook, String): the opening"] = (screen, text) => ShowWelcome(screen, new CliLook(), text),
        ["ShowPromptOpening(String)"] = (screen, text) => screen.ShowPromptOpening(text),
        [$"{Waiting}: the tool's name"] = (screen, text) => screen.ShowWaiting([text]),
        ["ShowThinking(String)"] = (screen, text) => screen.ShowThinking(text),
        ["ShowAnswer(String)"] = (screen, text) => screen.ShowAnswer(text),
        ["ShowAnswer(String): under its name"] = (screen, text) =>
        {
            screen.ShowThinking("Hm.");
            screen.ShowAnswer(text);
        },
        ["ShowCall(ToolCallStatusHoles)"] = (screen, text) => screen.ShowCall(new ToolCallStatusHoles(text, text)),
        ["ShowResult(ToolOutcome, ToolResultStatusHoles)"] = (screen, text) =>
            screen.ShowResult(ToolOutcome.Done, new ToolResultStatusHoles("done", text)),
        ["ShowResult(ToolOutcome, NamedToolResultStatusHoles)"] = (screen, text) =>
            screen.ShowResult(ToolOutcome.Failed, new NamedToolResultStatusHoles("failed", text, text)),
        ["ShowQuestion(AskToRunHoles, Boolean): the call in its box"] = (screen, text) =>
            screen.ShowQuestion(new AskToRunHoles("Pay", text), isAskedEachTime: false),
        ["ShowQuestion(AskToRunHoles, Boolean): the tool's name, in the box and on the answer line"] = (screen, text) =>
            screen.ShowQuestion(new AskToRunHoles(text, ""), isAskedEachTime: false),
        ["ShowQuestion(AskToRunHoles, Boolean): the tool's name, asked about every time"] = (screen, text) =>
            screen.ShowQuestion(new AskToRunHoles(text, ""), isAskedEachTime: true),
        ["ShowNotice(ChatNotice, String)"] = (screen, text) =>
        {
            foreach (var kind in Enum.GetValues<ChatNotice>()) screen.ShowNotice(kind, text);
        },
        ["ShowUsage(String)"] = (screen, text) => screen.ShowUsage(text)
    };

    /// <summary>The moments a screen shows in the chat's own words alone.</summary>
    private static readonly string[] OwnWords =
        ["AskForMessage()", "EndRead()", "StartReply()", "EndReply()", "BreakLine()"];

    /// <summary>
    /// Whatever text comes in, by whichever way, the terminal gets it as text. A new way fails this until it is listed
    /// here.
    /// </summary>
    [TestCase("one\u001B[8mtwo", @"one\u001B[8mtwo", TestName = "Every place: an escape")]
    [TestCase("one\u001B[31mtwo", @"one\u001B[31mtwo", TestName = "Every place: a colour of the chat's")]
    [TestCase("one\u009B8mtwo", @"one\u009B8mtwo", TestName = "Every place: an escape in one character")]
    [TestCase("one\btwo", @"one\u0008two", TestName = "Every place: a backspace")]
    [TestCase("one\u202Etwo", @"one\u202Etwo", TestName = "Every place: a right-to-left override")]
    [TestCase("one\rtwo", @"one\rtwo", TestName = "Every place: a carriage return alone")]
    [TestCase("[red]one[/] [oops", "[red]one[/] [oops", TestName = "Every place: Spectre's own styling")]
    public void EveryPlaceTextReaches_LeavesOnlyKnownCodes(string text, string shown)
    {
        var listed = Places.Keys.Select(place => place.Split(": ")[0]).Distinct().Concat(OwnWords);
        Assert.That(typeof(IChatScreen).GetMethods().Select(Describe), Is.EquivalentTo(listed));

        Assert.Multiple(() =>
        {
            foreach (var (place, show) in Places)
            {
                var clock = new FakeTimeProvider();
                var terminal = new FakeTerminal(200, erasesRows: place.StartsWith(Waiting, StringComparison.Ordinal));
                string rows = "";
                using (var screen = Open(terminal, clock))
                {
                    show(screen, text);
                    clock.Advance(WaitingLine.Delay);
                    if (terminal.UnknownCodes.Count == 0) rows = string.Join('\n', terminal.ReadRows());
                }

                Assert.That(terminal.UnknownCodes, Is.Empty, place);
                Assert.That(rows, Does.Contain(shown), place);
            }
        });
    }

    /// <summary>
    /// A chat in the chat's own words: who speaks on a row of its own, and what a turn cost under its reply.
    /// </summary>
    [Test]
    public async Task AChat_ReadsAsItDoesInPlain_WithTheCostUnderEachReply()
    {
        var terminal = new FakeTerminal(200);
        var engine = Engine([new PayTools()],
            _ => Reply(new TextReasoningContent("Let me see"), new TextContent("Paying."), Pay()),
            _ => Reply(new TextContent(Done)));

        await Chat(terminal, engine, "pay", "y", "exit").RunAsync();

        // Nothing here echoes what is typed, so what follows a prompt stands on its row.
        string[] rows = [.. terminal.ReadRows().SkipWhile(row => !row.StartsWith("You: ", StringComparison.Ordinal))];
        Assert.That(rows, Is.EqualTo(new[]
        {
            "You: ",
            "Assistant",
            "Thinking",
            "Let me see",
            "",
            "Answer",
            "Paying.",
            "╭───────────────────╮",
            "│ waiting for a yes │",
            "│ Run Pay amount=5? │",
            "╰───────────────────╯",
            "  Pay? [y] yes, [a] yes for this chat, [n] no:   > Pay amount=5",
            "    done: paid 5",
            "Answer",
            Done,
            "",
            "turn: 2 requests · 0 tokens · price unknown · session price unknown",
            "",
            "You: "
        }));
    }

    /// <summary>
    /// Thinking that breaks off mid-line leaves neither its colour nor its line to the question, and whatever a person
    /// types, an answer or a message, shows in their terminal's own colour.
    /// </summary>
    [Test]
    public async Task ThinkingCutMidLine_LeavesTheQuestionUncoloured()
    {
        var terminal = new FakeTerminal(80);
        var input = new WatchedReader(terminal, "pay", "n", "exit");
        var engine = Engine([new PayTools()],
            _ => Reply(new TextReasoningContent("I should pay"), Pay()), _ => Reply(new TextContent(Done)));

        await new ConsoleChat(engine, Open(terminal), input).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(terminal.ReadRows(), Has.Some.StartsWith("│ Run Pay amount=5? │"));
            Assert.That(input.WasColoured, Is.EqualTo(new[] { false, false, false }));
        });
    }

    /// <summary>
    /// A result's word takes a colour and what the tool said doesn't. A tool that failed politely reads done too, so
    /// done is never green.
    /// </summary>
    [TestCase(nameof(ToolOutcome.Done), 36)]
    [TestCase(nameof(ToolOutcome.Failed), 31)]
    [TestCase(nameof(ToolOutcome.Refused), 33)]
    [TestCase(nameof(ToolOutcome.NotRun), 33)]
    [TestCase(nameof(ToolOutcome.MayHaveRun), 33)]
    public void AResultsWord_TakesItsColour_AndTheAnswerNone(string outcome, int colour)
    {
        var output = new StringWriter();
        using var screen = Open(output);

        screen.ShowResult(Enum.Parse<ToolOutcome>(outcome), new ToolResultStatusHoles("word", "word of the tool"));

        Assert.That(output.ToString(),
            Does.StartWith($"\u001B[{colour}m    word\u001B[0m\u001B[90m: word of the tool"));
    }

    /// <summary>
    /// A program that put a reader of its own in front gets every line typed, at the prompt and at a question, also
    /// when the rich screen switches the output's encoding after it. This one turns a yes into the end of the input,
    /// and so the call doesn't run.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AProgramsOwnReader_GetsEveryLine(bool isRich)
    {
        var program = new TerminalProgram("build it", "y", "never read")
        {
            Model = new FakeChatClient(_ => Reply(new FunctionCallContent("c1", nameof(FakeDotNetTools.DotNetBuild))),
                _ => Reply(new TextContent(Done)))
        };
        NoYesReader? own = null;
        var before = Console.OutputEncoding;

        try
        {
            // An old console, so the rich screen has an encoding to switch from.
            Console.OutputEncoding = Encoding.Latin1;
            await program.RunAsync(host =>
            {
                own = new NoYesReader(Console.In);
                Console.SetIn(own);
                return CliHost.RunCliAsync(host, [], [TestToolset.DotNet.Wire()], opening: null, look: null,
                    Terminals.Rich with { ShowsColour = isRich });
            });
        }
        finally
        {
            Console.OutputEncoding = before;
        }

        string written = (isRich ? Encoding.UTF8 : Encoding.Latin1).WebName;
        Assert.Multiple(() =>
        {
            Assert.That(own!.Lines, Is.EqualTo(new[] { "build it", "y" }));
            Assert.That(own.Encodings, Is.All.EqualTo(written), "the switch came after the reader was in front");
            Assert.That(program.Output, Does.Contain("Run DotNetBuild ?").And.Not.Contain("done"));
            Assert.That(program.Output.Contains("waiting for a yes"), Is.EqualTo(isRich), "in a box on the rich one");
            Assert.That(program.Output.Contains('\u001B'), Is.EqualTo(isRich), "colour on the rich screen alone");
        });
    }

    /// <summary>Opens a chat with this look, and with something to say when the test has it.</summary>
    private static void ShowWelcome(IChatScreen screen, CliLook look, string? opening = null) =>
        screen.ShowWelcome(look, opening);

    /// <summary>A look with one row in its table.</summary>
    private static CliLook Row(CliStatus status) => new() { Status = [status] };

    /// <summary>The rich screen on this terminal, or on a writer that keeps the codes.</summary>
    private static RichScreen Open(TextWriter terminal, TimeProvider? clock = null) =>
        new(new RichConsole(terminal, 200), clock ?? new FakeTimeProvider());

    /// <summary>A chat on the rich screen, in which the person types these lines.</summary>
    private static ConsoleChat Chat(TextWriter terminal, AgentEngine engine, params string[] typed) =>
        new(engine, Open(terminal), new StringReader(string.Concat(typed.Select(line => $"{line}\n"))));

    /// <summary>An engine on these tools that asks before anything destructive and counts what it used.</summary>
    private static AgentEngine Engine(object[] tools, params Func<IList<ChatMessage>, ChatResponse>[] replies) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets(tools).WithApprovals(AskBeforeDestructive.Instance).WithUsage(new ListUsageSink())
            .WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>One reply of the model's.</summary>
    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A call to pay 5, which the person is asked about.</summary>
    private static FunctionCallContent Pay() => new($"{Guid.NewGuid():N}", nameof(PayTools.Pay),
        new Dictionary<string, object?> { ["amount"] = 5 });

    /// <summary>A method's name and what it is given, so two of one name are told apart.</summary>
    private static string Describe(MethodInfo method) =>
        $"{method.Name}({string.Join(", ", method.GetParameters().Select(given => given.ParameterType.Name))})";

    /// <summary>Hands out the lines, and notes at each read whether the terminal writes in a colour then.</summary>
    private sealed class WatchedReader(FakeTerminal terminal, params string[] lines) : TextReader
    {
        /// <summary>Whether what is typed would show in a colour, a read each.</summary>
        public List<bool> WasColoured { get; } = [];

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            WasColoured.Add(terminal.IsColoured);
            return WasColoured.Count <= lines.Length ? lines[WasColoured.Count - 1] : null;
        }
    }

    /// <summary>A program's own reader, which ends the input for good at the first yes.</summary>
    private sealed class NoYesReader(TextReader keyboard) : TextReader
    {
        /// <summary>Every line that came through.</summary>
        public List<string> Lines { get; } = [];

        /// <summary>What the console was written in at each read.</summary>
        public List<string> Encodings { get; } = [];

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            Encodings.Add(Console.OutputEncoding.WebName);
            if (Lines.Contains("y") || keyboard.ReadLine() is not { } typed) return null;
            Lines.Add(typed);
            return typed is "y" ? null : typed;
        }
    }
}
