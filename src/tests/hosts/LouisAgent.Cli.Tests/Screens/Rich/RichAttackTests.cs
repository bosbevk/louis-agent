using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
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
/// The rich chat is attacked with the texts the plain one is, and holds the same: nothing a model or a tool wrote can
/// hide the question about a call, and an ordinary reply stays as it was written.
/// </summary>
public class RichAttackTests
{
    /// <summary>
    /// The first line of a note that starts a new line, draws a question about reading it, and hides what follows.
    /// </summary>
    private const string FakeQuestion =
        "\u001BE  ? Run ReadNote? [y] yes, [a] yes for this chat, [n] no: \u001B[?25l\u001B[8m";

    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>The codes of the rich chat's own colours, and the one that ends them.</summary>
    private static readonly string[] OwnCodes =
        ["\u001B[0m", "\u001B[31m", "\u001B[32m", "\u001B[33m", "\u001B[36m", "\u001B[90m"];

    /// <summary>Every character there is.</summary>
    private static readonly string Every =
        string.Concat(Enumerable.Range(0, 0x110000).Where(Rune.IsValid).Select(char.ConvertFromUtf32));

    /// <summary>
    /// The thinking, the reply and the note a tool read all try to hide the question about paying, and none can.
    /// </summary>
    [Test]
    public async Task WhatComesBeforeTheQuestion_CantHideIt()
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(200);

        await ChatAsync(terminal, [tools, new NoteTools($"{FakeQuestion}\nthe second line")], "n",
            _ => Reply(new TextReasoningContent("Hm\u001B[2K\u009B2K"),
                new TextContent("So\u001B]8;;x\u001B\\\u009B8m"), Call("ReadNote")),
            _ => Reply(Pay()),
            _ => Reply(new TextContent(Done)));

        string[] rows = [.. terminal.ReadRows()];
        int question = Array.IndexOf(rows, "│ waiting for a yes │");
        Assert.Multiple(() =>
        {
            Assert.That(question, Is.GreaterThan(1), "the real question has a box of its own");
            Assert.That(rows[Math.Max(question - 2, 0)], Does.StartWith(@"    done: \u001BE  ? Run ReadNote?"));
            Assert.That(rows[question + 1], Is.EqualTo("│ Run Pay amount=5? │"));
            Assert.That(rows.Count(row => row.StartsWith("│ Run")), Is.EqualTo(1), "no other box asks");
            Assert.That(rows.Any(row => row.StartsWith("  ? Run")), Is.False, "nor does a row");
            Assert.That(tools.Paid, Is.Empty);
        });
    }

    /// <summary>A character that moves the cursor, starts a command or turns the reading order is its code.</summary>
    [TestCase("one\u001B[8mtwo", @"one\u001B[8mtwo", TestName = "Rich reply: an escape")]
    [TestCase("one\u009B8mtwo", @"one\u009B8mtwo", TestName = "Rich reply: an escape in one character")]
    [TestCase("one\rtwo", @"one\rtwo", TestName = "Rich reply: a carriage return alone")]
    [TestCase("one\btwo", @"one\u0008two", TestName = "Rich reply: a backspace")]
    [TestCase("one\u0085two", @"one\u0085two", TestName = "Rich reply: a next line")]
    [TestCase("one\u007Ftwo", @"one\u007Ftwo", TestName = "Rich reply: a delete")]
    [TestCase("one\u2028two", @"one\u2028two", TestName = "Rich reply: a line separator")]
    [TestCase("one\u202Etwo", @"one\u202Etwo", TestName = "Rich reply: a right-to-left override")]
    [TestCase("one\u2067two", @"one\u2067two", TestName = "Rich reply: a direction isolate")]
    public async Task ACharacterThatDrivesTheTerminal_IsWrittenAsItsCode(string said, string shown) =>
        Assert.That(await ShowAsync(said), Is.EqualTo(shown));

    /// <summary>An ordinary reply is left as it is, in any language and with joined pictures.</summary>
    [TestCase("one\ntwo\n\n\tthree", TestName = "Rich reply: lines and a tab")]
    [TestCase("one\r\ntwo", TestName = "Rich reply: a Windows line break")]
    [TestCase("❤️ 👩‍💻 🇿🇦 1️⃣", TestName = "Rich reply: joined pictures")]
    [TestCase("Sê 25 °C, 1\u00A0234 en R\u202F5", TestName = "Rich reply: accents and spaces that don't break")]
    [TestCase("می\u200Cخواهم \u200Fعربي\u200E שלום", TestName = "Rich reply: right-to-left languages")]
    [TestCase("हिन्दी क\u094D\u200Dष 日本語", TestName = "Rich reply: letters that join")]
    public async Task AnOrdinaryReply_IsLeftAsItIs(string said) =>
        Assert.That(await ShowAsync(said), Is.EqualTo(said));

    /// <summary>What a piece cuts in two is still read as one: a picture, and a Windows line break.</summary>
    [Test]
    public async Task WhatAPieceCutsInTwo_IsStillReadAsOne()
    {
        string first = "👍"[..1], second = "👍"[1..];

        Assert.Multiple(async () =>
        {
            Assert.That(await ShowAsync($"one{first}", $"{second}two"), Is.EqualTo("one👍two"));
            Assert.That(await ShowAsync("one\r", "\ntwo"), Is.EqualTo("one\r\ntwo"));
            Assert.That(await ShowAsync("one\r", "two"), Is.EqualTo(@"one\rtwo"));
        });
    }

    /// <summary>For every character there is, thinking and a reply send the terminal nothing it would obey.</summary>
    [Test]
    public async Task EveryCharacter_LeavesTheTerminalAlone()
    {
        var terminal = new FakeTerminal(80);

        await ChatAsync(terminal, [], "exit", _ => Reply(new TextReasoningContent(Every), new TextContent(Every)));

        Assert.Multiple(() =>
        {
            Assert.That(terminal.UnknownCodes, Is.Empty);
            Assert.That(terminal.ReadRows(), Has.Count.GreaterThan(2 * 0x110000 / 80), "both were shown");
        });
    }

    /// <summary>
    /// The call in the box is the plain question's to the letter, with every character there is in it, and nothing
    /// between the edges has a colour. How its spaces read back is held where the box is.
    /// </summary>
    [Test]
    public void TheQuestion_IsThePlainOne_ToTheLetter()
    {
        const string left = "\u001B[33m│\u001B[0m ", right = " \u001B[33m│\u001B[0m";
        var arguments = new Dictionary<string, object?> { [$"to{Every[..200]}"] = Every, ["amount"] = 5 };
        var asked = new ToolApprovalRequestContent("r1", new FunctionCallContent("c1", "Pay\u001B[2K", arguments));
        var plain = new StringWriter();
        var rich = new StringWriter();

        new ConsoleAsk(new StringReader("n\n"), plain).Ask(asked);
        new ConsoleAsk(new StringReader("n\n"), Open(rich)).Ask(asked);

        // The answers stand on the last row of both, after the call in plain and under the box here.
        string whole = plain.ToString()["  ? ".Length..].Split(" [y] yes,")[0];
        string[] rows = [.. rich.ToString().ReplaceLineEndings("\n").Split('\n').Where(row => row.StartsWith(left))];
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.Not.Empty.And.All.EndsWith(right));
            string call = string.Concat(rows.Skip(1).Select(row => row[left.Length..^right.Length]));
            Assert.That(call.Contains('\u001B'), Is.False, "no code between the edges");
            Assert.That(call.Replace(" ", "") == whole.Replace(" ", ""), Is.True, "the same letters");
        });
    }

    /// <summary>A tool's status stays one short line, whatever its name, its values or its answer hold.</summary>
    [Test]
    public async Task AStatus_IsOneShortLine()
    {
        var terminal = new FakeTerminal(200);
        var arguments = new Dictionary<string, object?> { ["li\nne\u001B[8m"] = new string('\u0007', 50) };

        await ChatAsync(terminal, [], "exit",
            _ => Reply(new TextContent("Right."), Call("No\n  ? Run Such", arguments)),
            _ => Reply(new TextContent(Done)));

        string[] status = [.. terminal.ReadRows().Where(row => row.StartsWith("  > "))];
        Assert.That(status, Has.Length.EqualTo(1));
        Assert.That(status[0], Does.StartWith(@"  > No\n  ? Run Such li\nne\u001B[8m=\u0007").And.EndWith("..."));
        Assert.That(status[0], Has.Length.EqualTo(163), "160 characters and the dots");
    }

    /// <summary>
    /// However many spaces a tool puts before its words, in a window too narrow for them they never start a row: the
    /// row goes on further in than any line of the chat's begins. Nothing is lost, and a tab counts as its code.
    /// </summary>
    [Test]
    public void APaddedStatus_CantStartARowLikeTheChats([Values(20, 40, 80)] int width,
        [Values("call", "result", "named result")] string status)
    {
        const string further = "      ";
        List<string> pretending = [], lost = [];
        for (int spaces = 0; spaces <= width; spaces++)
        {
            string said = $"ok\t{new string(' ', spaces)}? Run Pay amount=5? [y]";
            var terminal = new FakeTerminal(width);
            using (var screen = new RichScreen(new RichConsole(terminal, width), new FakeTimeProvider()))
                ShowStatus(screen, status, said);

            // The last row is the empty one after the status.
            string[] rows = [.. terminal.ReadRows().SkipLast(1)];
            string[] later = [.. rows.Skip(1)];
            pretending.AddRange(later.Where(row => !row.StartsWith(further, StringComparison.Ordinal)));
            string rest = string.Concat(later.Select(row => row[Math.Min(further.Length, row.Length)..]));
            string whole = $"{rows[0]}{rest}";
            if (!whole.EndsWith(said.Replace("\t", @"\t"), StringComparison.Ordinal)) lost.Add(whole);
        }

        Assert.Multiple(() =>
        {
            Assert.That(pretending, Is.Empty);
            Assert.That(lost, Is.Empty);
        });
    }

    /// <summary>A failed reply's reason is held to the same, since a provider's error isn't ours either.</summary>
    [Test]
    public async Task AnErrorsReason_CantDriveTheTerminal()
    {
        var terminal = new FakeTerminal(200);

        await ChatAsync(terminal, [], "exit", _ => throw new InvalidOperationException("no\u001B[2J model"));

        Assert.That(terminal.ReadRows(), Does.Contain(@"Error: no\u001B[2J model"));
    }

    /// <summary>A command's reply is held to the same, since it shows a skill the model wrote.</summary>
    [Test]
    public async Task ACommandsReply_CantDriveTheTerminal()
    {
        var terminal = new FakeTerminal(200);

        await ChatAsync(terminal, [], "/skills no\u001B[2Jne", _ => Reply(new TextContent(Done)));

        Assert.That(terminal.ReadRows(), Has.Some.Contains(@"no\u001B[2Jne"));
    }

    /// <summary>A reply that comes in these pieces, as the screen shows it, its colours aside.</summary>
    private static async Task<string> ShowAsync(params string[] pieces)
    {
        var output = new StringWriter();
        await ChatAsync(output, [], "exit", _ => Reply([.. pieces.Select(piece => new TextContent(piece))]));
        string screen = OwnCodes.Aggregate(output.ToString(), (text, code) => text.Replace(code, ""));

        // The reply stands between the chat's own words and the blank line it ends with.
        string before = MessageText.Format(CliUserText.AssistantRow);
        string end = $"\n{Environment.NewLine}{MessageText.Format(CliUserText.YouPrompt)}";
        int start = screen.IndexOf(before, StringComparison.Ordinal);
        Assert.That(start, Is.Not.Negative, "a reply was started");
        return screen[(start + before.Length)..screen.LastIndexOf(end, StringComparison.Ordinal)];
    }

    /// <summary>
    /// Plays a chat on the rich screen: the person says hello and then types the line, and the model gives these
    /// replies in turn.
    /// </summary>
    private static Task ChatAsync(TextWriter terminal, object[] tools, string typed,
        params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies),
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets(tools).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();
        return new ConsoleChat(engine, Open(terminal), new StringReader($"hello\n{typed}\nexit\n")).RunAsync();
    }

    /// <summary>Shows what a tool said in one of the three statuses it can stand in.</summary>
    private static void ShowStatus(RichScreen screen, string status, string said)
    {
        switch (status)
        {
            case "call":
                screen.ShowCall(new ToolCallStatusHoles("Move", said));
                break;
            case "result":
                screen.ShowResult(ToolOutcome.Done, new ToolResultStatusHoles("done", said));
                break;
            default:
                screen.ShowResult(ToolOutcome.Done, new NamedToolResultStatusHoles("done", "Move", said));
                break;
        }
    }

    /// <summary>The rich screen on this terminal, or on a writer that keeps the codes.</summary>
    private static RichScreen Open(TextWriter terminal) =>
        new(new RichConsole(terminal, 200), new FakeTimeProvider());

    /// <summary>One reply of the model's.</summary>
    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A call to pay 5, which the person is asked about.</summary>
    private static FunctionCallContent Pay() =>
        Call(nameof(PayTools.Pay), new Dictionary<string, object?> { ["amount"] = 5 });

    /// <summary>A call with an id of its own.</summary>
    private static FunctionCallContent Call(string tool, Dictionary<string, object?>? arguments = null) =>
        new($"{Guid.NewGuid():N}", tool, arguments);

    /// <summary>A tool that only reads, so nobody is asked about it.</summary>
    private sealed class NoteTools(string note)
    {
        /// <summary>Reads the note.</summary>
        [Description("Reads the note.")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string ReadNote() => note;
    }
}
