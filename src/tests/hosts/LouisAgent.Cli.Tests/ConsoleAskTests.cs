using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// A call the host's policy asks about is put to the person in the console, who answers yes, yes for this chat, or no.
/// The call runs only on a yes; anything else, a closed input among them, runs nothing, and the reply still ends. The
/// answer goes on the record through the engine.
/// </summary>
public class ConsoleAskTests
{
    /// <summary>What the model says once the call is answered.</summary>
    private const string Done = "All done.";

    /// <summary>A destructive tool that keeps the amounts it paid.</summary>
    private sealed class PayTools
    {
        /// <summary>The amounts paid, in order.</summary>
        internal List<int> Paid { get; } = [];

        /// <summary>Pays the amount.</summary>
        [Description("Pays an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay([Description("The amount.")] int amount)
        {
            Paid.Add(amount);
            return $"paid {amount}";
        }
    }

    /// <summary>The person is asked about the call, and it runs only on a yes; the reply ends either way.</summary>
    [TestCase("y", true)]
    [TestCase("Y", true)]
    [TestCase("a", true)]
    [TestCase("n", false)]
    [TestCase("", false)]
    [TestCase("maybe", false)]
    public async Task ThePersonIsAsked_AndTheCallRunsOnlyOnAYes(string answer, bool runs)
    {
        var tools = new PayTools();
        var output = new StringWriter();
        var input = new StringReader($"pay 5\n{answer}\nexit\n");

        await new ConsoleChat(Engine(tools), input, output).RunAsync();

        var asked = new AskToRunHoles("Pay", "amount=5");
        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain(MessageText.Format(CliUserText.AskToRun, asked)));
            Assert.That(tools.Paid, runs ? Is.EqualTo(new[] { 5 }) : Is.Empty);
            Assert.That(output.ToString(), Does.Contain(Done));
        });
    }

    /// <summary>
    /// The person's answer in the console goes on the record through the engine, after the request it answers and
    /// naming it: a yes as approved, yes for this chat as that, and anything else as rejected.
    /// </summary>
    [TestCase("y", DecisionKind.Approved)]
    [TestCase("a", DecisionKind.ApprovedForThisChat)]
    [TestCase("n", DecisionKind.Rejected)]
    public async Task TheAnswer_IsOnTheRecord_NamingItsRequest(string answer, DecisionKind decided)
    {
        var sink = new InMemoryAuditSink();
        var input = new StringReader($"pay 5\n{answer}\nexit\n");

        await new ConsoleChat(Engine(new PayTools(), sink), input, new StringWriter()).RunAsync();

        string? request = sink.Decisions.FirstOrDefault(line => line.Decided == DecisionKind.Asked)?.Request;
        Assert.That(sink.Decisions.Select(line => (line.Decided, line.Request)),
            Is.EqualTo(new[] { (DecisionKind.Asked, request), (decided, request) }));
    }

    /// <summary>A closed input answers nothing, so the call doesn't run.</summary>
    [Test]
    public async Task AClosedInput_RunsNothing()
    {
        var tools = new PayTools();

        await new ConsoleChat(Engine(tools), new StringReader("pay 5\n"), new StringWriter()).RunAsync();

        Assert.That(tools.Paid, Is.Empty);
    }

    /// <summary>
    /// A model that pays 5, then says it's done, on an engine that asks before anything destructive, auditing to the
    /// sink given or the shared one.
    /// </summary>
    private static AgentEngine Engine(PayTools tools, InMemoryAuditSink? sink = null)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("c1", "Pay", new Dictionary<string, object?> { ["amount"] = 5 })])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, Done)));
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(sink ?? InMemoryAuditSink.Shared).Build();
    }
}
