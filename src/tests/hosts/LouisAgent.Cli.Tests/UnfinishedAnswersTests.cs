using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// When a reply asks about several calls and the person doesn't get to the end of them, none of those calls runs: not
/// then, and not with their next message, even one they said yes to or allowed for the whole chat.
/// </summary>
public class UnfinishedAnswersTests
{
    /// <summary>What the model says whenever it calls nothing.</summary>
    private const string Done = "All done.";

    /// <summary>A yes to the first call and then the end of the input pays nothing.</summary>
    [Test]
    public async Task AYesAndThenTheInputEnds_PaysNothing()
    {
        var tools = new PayTools();
        var chat = new ConsoleChat(Engine(tools, Paying(5, 7), Says(Done)), new StringReader("pay both\ny\n"),
            new StringWriter());

        await chat.RunAsync();

        Assert.That(tools.Paid, Is.Empty);
    }

    /// <summary>
    /// A yes to the first call and a stop at the second pays nothing, then or with the next message, whether the
    /// stopped read gives no line or the line the person types after it.
    /// </summary>
    [TestCase(null)]
    [TestCase("y")]
    public async Task AYesAndThenAStop_PaysNothing_ThenOrOnTheNextMessage(string? secondRead)
    {
        var tools = new PayTools();
        var output = new StringWriter();
        var input = new StopAtRead(3, "pay both", "y", secondRead, "hello", "exit");
        var chat = new ConsoleChat(Engine(tools, Paying(5, 7), Says(Done), Says(Done)), input, output);
        input.Stop = () => chat.TryStopReply();

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(output.ToString(), Does.Contain(MessageText.Format(CliUserText.Stopped)));
            Assert.That(output.ToString(), Does.Contain(Done), "hello has its own reply");
        });
    }

    /// <summary>
    /// The rich screen holds the same: after a yes in the first box and a stop at the second, neither is paid, then or
    /// with the next message, and both calls come back as not run.
    /// </summary>
    [TestCase(null)]
    [TestCase("y")]
    public async Task OnTheRichScreen_AYesAndThenAStop_PaysNothing_ThenOrOnTheNextMessage(string? secondRead)
    {
        var tools = new PayTools();
        var terminal = new FakeTerminal(80);
        var input = new StopAtRead(3, "pay both", "y", secondRead, "hello", "exit");
        var noKeys = new EarlyKeys(() => false, () => { });
        var screen = new RichScreen(new RichConsole(terminal, 80), new FakeTimeProvider(), terminal: null, noKeys);
        var chat = new ConsoleChat(Engine(tools, Paying(5, 7), Says(Done), Says(Done)), screen, input);
        input.Stop = () => chat.TryStopReply();

        await chat.RunAsync();

        string[] rows = [.. terminal.ReadRows()];
        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(rows.Count(row => row.StartsWith("│ waiting for a yes")), Is.EqualTo(2), "both were asked");
            Assert.That(rows, Does.Contain("[stopped]"));
            Assert.That(rows.Count(row => row.StartsWith("    not run, Pay amount=")), Is.EqualTo(2));
            Assert.That(rows, Does.Contain(Done), "hello has its own reply");
        });
    }

    /// <summary>
    /// A call allowed for the chat earlier is paid that once: a stop at the question beside it holds it back too, then
    /// and with the next message.
    /// </summary>
    [TestCase(null)]
    [TestCase("y")]
    public async Task ACallAllowedEarlier_IsNotPaidAgain_WhenTheQuestionBesideItIsStopped(string? stoppedRead)
    {
        var tools = new PayTools();
        var input = new StopAtRead(4, "pay 5", "a", "pay both", stoppedRead, "hello", "exit");
        var chat = new ConsoleChat(
            Engine(tools, Paying(5), Says(Done), Paying(5, 7), Says(Done), Says(Done)), input, new StringWriter());
        input.Stop = () => chat.TryStopReply();

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
            Assert.That(input.LinesRead, Is.EqualTo(6), "the chat went on to hello and to exit");
        });
    }

    /// <summary>A call allowed for the chat earlier isn't paid again if the input ends at the one beside it.</summary>
    [Test]
    public async Task ACallAllowedEarlier_IsNotPaidAgain_WhenTheInputEndsAtTheQuestionBesideIt()
    {
        var tools = new PayTools();
        var chat = new ConsoleChat(Engine(tools, Paying(5), Says(Done), Paying(5, 7), Says(Done)),
            new StringReader("pay 5\na\npay both\n"), new StringWriter());

        await chat.RunAsync();

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>A stop at the first question ends the asking: the second is never put to the person.</summary>
    [Test]
    public async Task AStopAtTheFirstQuestion_AsksNoOther()
    {
        var output = new StringWriter();
        var input = new StopAtRead(2, "pay both", "y", "exit");
        var chat = new ConsoleChat(Engine(new PayTools(), Paying(5, 7), Says(Done)), input, output);
        input.Stop = () => chat.TryStopReply();

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain("amount=5"));
            Assert.That(output.ToString(), Does.Not.Contain("amount=7"));
        });
    }

    /// <summary>Every question answered, a yes and a no: the yes runs alone.</summary>
    [Test]
    public async Task AYesAndThenANo_PaysTheFirstAlone()
    {
        var tools = new PayTools();
        var chat = new ConsoleChat(Engine(tools, Paying(5, 7), Says(Done)),
            new StringReader("pay both\ny\nn\nexit\n"), new StringWriter());

        await chat.RunAsync();

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>With no reply in progress there is nothing to stop, so Ctrl+C is left to end the program.</summary>
    [Test]
    public void WithNoReply_ThereIsNothingToStop() =>
        Assert.That(new ConsoleChat(Engine(new PayTools())).TryStopReply(), Is.False);

    /// <summary>A reply that pays these amounts, a call each.</summary>
    private static ChatMessage Paying(params int[] amounts) =>
        new(ChatRole.Assistant, [.. amounts.Select(PayCall)]);

    /// <summary>One call to pay the amount, with an id of its own.</summary>
    private static AIContent PayCall(int amount)
    {
        var arguments = new Dictionary<string, object?> { ["amount"] = amount };
        return new FunctionCallContent($"{Guid.NewGuid():N}", nameof(PayTools.Pay), arguments);
    }

    /// <summary>A reply in words.</summary>
    private static ChatMessage Says(string text) => new(ChatRole.Assistant, text);

    /// <summary>An engine that asks before anything destructive, its model giving these replies in turn.</summary>
    private static AgentEngine Engine(PayTools tools, params ChatMessage[] replies)
    {
        var script = replies.Select<ChatMessage, Func<IList<ChatMessage>, ChatResponse>>(reply =>
            _ => new ChatResponse(reply));
        var model = new FakeChatClient([.. script]);
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();
    }

    /// <summary>
    /// Hands out the lines, and stops the reply while one of them is being read, as Ctrl+C at a question does. A null
    /// is a read that gives no line.
    /// </summary>
    private sealed class StopAtRead(int stoppedRead, params string?[] lines) : TextReader
    {
        /// <summary>Stops the reply.</summary>
        public Action Stop { get; set; } = () => { };

        /// <summary>How many lines were asked for.</summary>
        public int LinesRead { get; private set; }

        /// <summary>The next line, once the reply is stopped when this is the read to stop at.</summary>
        public override string? ReadLine()
        {
            LinesRead++;
            if (LinesRead == stoppedRead) Stop();
            return LinesRead <= lines.Length ? lines[LinesRead - 1] : null;
        }
    }
}
