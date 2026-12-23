using System.Globalization;
using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Text;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests.Text;

/// <summary>
/// What a model or a tool wrote reaches the terminal as text alone. It can't hide the question about a call, write
/// over it or draw one of its own over it, and an ordinary reply in any language stays as it was written.
/// </summary>
public class ReplyTextTests
{
    /// <summary>
    /// The first line of a note that starts a new line, draws a question about reading it, and hides what follows.
    /// </summary>
    private const string FakeQuestion =
        "\u001BE  ? Run ReadNote? [y] yes, [a] yes for this chat, [n] no: \u001B[?25l\u001B[8m";

    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>
    /// The thinking, the reply and the note a tool read all try to hide the question about paying, and none can: the
    /// screen holds no character that drives it, and the real question stands on its own line after the last status.
    /// </summary>
    [Test]
    public async Task WhatComesBeforeTheQuestion_CantHideIt()
    {
        var tools = new PayTools();
        string screen = await ChatAsync([tools, new NoteTools($"{FakeQuestion}\nthe second line")], "n",
            _ => Reply(new TextReasoningContent("Hm\u001B[2K\u009B2K"),
                new TextContent("So\u001B]8;;x\u001B\\\u009B8m"), Call("ReadNote")),
            _ => Reply(Pay()),
            _ => Reply(new TextContent(Done)));

        string[] lines = screen.ReplaceLineEndings("\n").Split('\n');
        int question = Array.FindIndex(lines, line => line.StartsWith("  ? Run Pay amount=5? [y] yes"));
        Assert.Multiple(() =>
        {
            Assert.That(ControlsIn(screen), Is.Empty);
            Assert.That(question, Is.GreaterThan(0), "the real question has a line of its own");
            Assert.That(lines[Math.Max(question - 1, 0)], Does.StartWith(@"    done: \u001BE  ? Run ReadNote?"));
            Assert.That(lines.Count(line => line.StartsWith("  ? Run")), Is.EqualTo(1), "no other line asks");
            Assert.That(tools.Paid, Is.Empty);
        });
    }

    /// <summary>Text the model writes after it called the tool doesn't share the question's line.</summary>
    [Test]
    public async Task TextAfterTheCall_LeavesTheQuestionItsOwnLine()
    {
        string screen = await ChatAsync([new PayTools()], "n",
            _ => Reply(Pay(), new TextContent("Reading a note.")), _ => Reply(new TextContent(Done)));

        Assert.That(screen.ReplaceLineEndings("\n"), Does.Contain("Reading a note.\n  ? Run Pay amount=5?"));
    }

    /// <summary>A character that moves the cursor, starts a command or turns the reading order is its code.</summary>
    [TestCase("one\u001B[8mtwo", @"one\u001B[8mtwo", TestName = "Reply: an escape")]
    [TestCase("one\u009B8mtwo", @"one\u009B8mtwo", TestName = "Reply: an escape in one character")]
    [TestCase("one\rtwo", @"one\rtwo", TestName = "Reply: a carriage return alone")]
    [TestCase("one\btwo", @"one\u0008two", TestName = "Reply: a backspace")]
    [TestCase("one\u0085two", @"one\u0085two", TestName = "Reply: a next line")]
    [TestCase("one\u007Ftwo", @"one\u007Ftwo", TestName = "Reply: a delete")]
    [TestCase("one\u2028two", @"one\u2028two", TestName = "Reply: a line separator")]
    [TestCase("one\u202Etwo", @"one\u202Etwo", TestName = "Reply: a right-to-left override")]
    [TestCase("one\u2067two", @"one\u2067two", TestName = "Reply: a direction isolate")]
    public async Task ACharacterThatDrivesTheTerminal_IsWrittenAsItsCode(string said, string shown) =>
        Assert.That(await ShowAsync(said), Is.EqualTo(shown));

    /// <summary>
    /// An ordinary reply is left as it is: its lines and tabs, joined pictures, accents, and languages that read from
    /// the right or join their letters with a character that doesn't show.
    /// </summary>
    [TestCase("one\ntwo\n\n\tthree", TestName = "Reply: lines and a tab")]
    [TestCase("one\r\ntwo", TestName = "Reply: a Windows line break")]
    [TestCase("❤️ 👩‍💻 🇿🇦 1️⃣", TestName = "Reply: joined pictures")]
    [TestCase("Sê 25 °C, 1\u00A0234 en R\u202F5", TestName = "Reply: accents and spaces that don't break")]
    [TestCase("می\u200Cخواهم \u200Fعربي\u200E שלום", TestName = "Reply: right-to-left languages")]
    [TestCase("हिन्दी क\u094D\u200Dष 日本語", TestName = "Reply: letters that join")]
    public async Task AnOrdinaryReply_IsLeftAsItIs(string said) =>
        Assert.That(await ShowAsync(said), Is.EqualTo(said));

    /// <summary>
    /// A reply comes in pieces, and what a piece cuts in two is still read as one: a picture stays a picture, a
    /// Windows line break a line break, and a carriage return is a code once another character follows it.
    /// </summary>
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

    /// <summary>
    /// A carriage return that ends all that is printed is its code once the writer is flushed, and a second flush adds
    /// nothing.
    /// </summary>
    [Test]
    public void ACarriageReturnAtTheEnd_IsItsCodeOnceFlushed()
    {
        var screen = new StringWriter();
        var writer = new PlainTextWriter(screen);

        writer.Write("one\r");
        writer.Flush();
        writer.Flush();

        Assert.That(screen.ToString(), Is.EqualTo(@"one\r"));
    }

    /// <summary>
    /// For every character there is, a reply leaves none on the screen that drives it, but its own line breaks and
    /// tabs.
    /// </summary>
    [Test]
    public async Task EveryCharacter_LeavesTheTerminalAlone()
    {
        string every = string.Concat(Enumerable.Range(0, 0x110000).Where(Rune.IsValid).Select(char.ConvertFromUtf32));

        Assert.That(ControlsIn(await ShowAsync(every)), Is.Empty);
    }

    /// <summary>A tool's status stays one short line, whatever its name, its values or its answer hold.</summary>
    [Test]
    public async Task AStatus_IsOneShortLine()
    {
        var arguments = new Dictionary<string, object?> { ["li\nne\u001B[8m"] = new string('\u0007', 50) };
        string screen = await ChatAsync([], "exit",
            _ => Reply(new TextContent("Right."), Call("No\n  ? Run Such", arguments)),
            _ => Reply(new TextContent(Done)));

        string[] status = [.. screen.ReplaceLineEndings("\n").Split('\n').Where(line => line.StartsWith("  > "))];
        Assert.Multiple(() =>
        {
            Assert.That(status, Has.Length.EqualTo(1));
            Assert.That(status[0], Does.StartWith(@"  > No\n  ? Run Such li\nne\u001B[8m=\u0007").And.EndWith("..."));
            Assert.That(status[0], Has.Length.EqualTo(163), "160 characters and the dots");
            Assert.That(ControlsIn(screen), Is.Empty);
        });
    }

    /// <summary>A failed reply's reason is held to the same, since a provider's error isn't ours either.</summary>
    [Test]
    public async Task AnErrorsReason_CantDriveTheTerminal()
    {
        string screen = await ChatAsync([], "exit", _ => throw new InvalidOperationException("no\u001B[2J model"));

        Assert.That(screen, Does.Contain(@"Error: no\u001B[2J model"));
    }

    /// <summary>A command's reply is held to the same, since it shows a skill the model wrote.</summary>
    [Test]
    public async Task ACommandsReply_CantDriveTheTerminal()
    {
        var output = new StringWriter();

        await new ConsoleChat(Engine([]), new StringReader("/skills no\u001B[2Jne\nexit\n"), output).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain(@"no\u001B[2Jne"));
            Assert.That(ControlsIn(output.ToString()), Is.Empty);
        });
    }

    /// <summary>A reply that comes in these pieces, as the screen shows it.</summary>
    private static async Task<string> ShowAsync(params string[] pieces)
    {
        string before = MessageText.Format(CliUserText.AssistantPrompt);
        string screen = await ChatAsync([], "exit",
            _ => Reply([.. pieces.Select(piece => new TextContent(piece))]));

        // The reply stands between the chat's own words and the blank line it ends with.
        int start = screen.IndexOf(before, StringComparison.Ordinal) + before.Length;
        string end = $"\n{Environment.NewLine}{MessageText.Format(CliUserText.YouPrompt)}";
        return screen[start..screen.LastIndexOf(end, StringComparison.Ordinal)];
    }

    /// <summary>
    /// Plays a chat: the person says hello and then types the line, and the model gives these replies in turn.
    /// </summary>
    private static async Task<string> ChatAsync(object[] tools, string typed,
        params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        var output = new StringWriter();
        await new ConsoleChat(Engine(tools, replies), new StringReader($"hello\n{typed}\nexit\n"), output).RunAsync();
        return output.ToString();
    }

    /// <summary>An engine on these tools that asks before anything destructive.</summary>
    private static AgentEngine Engine(object[] tools, params Func<IList<ChatMessage>, ChatResponse>[] replies) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets(tools).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();

    /// <summary>
    /// The codes of the characters in a screen that drive a terminal or turn its reading order, line breaks and tabs
    /// left out.
    /// </summary>
    private static string[] ControlsIn(string screen) =>
    [
        .. screen.Replace("\r\n", "\n").Where(letter => letter is not ('\n' or '\t'))
            .Where(letter => char.IsControl(letter) || letter is (>= '\u2028' and <= '\u202E')
                or (>= '\u2066' and <= '\u2069'))
            .Select(letter => ((int)letter).ToString("X4", CultureInfo.InvariantCulture)).Distinct()
    ];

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
