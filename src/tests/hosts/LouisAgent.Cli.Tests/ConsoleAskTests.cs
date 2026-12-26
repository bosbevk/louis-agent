using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Cli.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal.Time;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// A call the host's policy asks about is put to the person in the console, who answers yes, yes for this chat, or no,
/// and only yes or no where the call is asked about every time. The call runs only on a yes; anything else, a closed
/// input among them, runs nothing, and the reply still ends. The answer goes on the record through the engine.
/// </summary>
public class ConsoleAskTests
{
    /// <summary>What the model says once the call is answered.</summary>
    private const string Done = "All done.";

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

    /// <summary>A call asked about every time is offered a yes or a no, and a yes runs it.</summary>
    [Test]
    public async Task AMarkedQuestion_OffersYesOrNo_AndAPlainYesRunsTheCall()
    {
        var tools = new PayTools();
        var output = new StringWriter();
        var input = new StringReader("pay 5\ny\nexit\n");

        await new ConsoleChat(Engine(tools, policy: new AsksEachTime()), input, output).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain("  ? Run Pay amount=5? [y] yes, [n] no: "));
            Assert.That(output.ToString(), Does.Not.Contain("[a]"));
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>
    /// A yes for this chat that wasn't offered is a no: nothing runs, and the person reads just what an n gives.
    /// </summary>
    [TestCase("a")]
    [TestCase("A")]
    [TestCase("ForThisChat")]
    public async Task AMarkedQuestion_TakesNoYesForTheChat(string answer)
    {
        var tools = new PayTools();
        var sink = new InMemoryAuditSink();
        var output = new StringWriter();
        var refused = new StringWriter();
        var input = new StringReader($"pay 5\n{answer}\nexit\n");

        await new ConsoleChat(Engine(tools, sink, new AsksEachTime()), input, output).RunAsync();
        var no = new StringReader("pay 5\nn\nexit\n");
        await new ConsoleChat(Engine(new PayTools(), policy: new AsksEachTime()), no, refused).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Is.EqualTo(refused.ToString()));
            Assert.That(output.ToString(), Does.Contain(Done));
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(sink.Decisions.Select(line => line.Decided),
                Is.EqualTo(new[] { DecisionKind.Asked, DecisionKind.Rejected }));
        });
    }

    /// <summary>A closed input answers nothing, so the call doesn't run.</summary>
    [Test]
    public async Task AClosedInput_RunsNothing()
    {
        var tools = new PayTools();

        await new ConsoleChat(Engine(tools), new StringReader("pay 5\n"), new StringWriter(), new HurriedClock())
            .RunAsync();

        Assert.That(tools.Paid, Is.Empty);
    }

    /// <summary>A host's own policy that asks about every tool, every time.</summary>
    private sealed class AsksEachTime : IApprovalPolicy
    {
        /// <summary>The one answer, whatever the tool.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => ToolApproval.AskEachTime;
    }

    /// <summary>
    /// A model that pays 5, then says it's done, on an engine that asks by the policy given, before anything
    /// destructive otherwise, auditing to the sink given or the shared one.
    /// </summary>
    private static AgentEngine Engine(PayTools tools, InMemoryAuditSink? sink = null, IApprovalPolicy? policy = null)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("c1", "Pay", new Dictionary<string, object?> { ["amount"] = 5 })])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, Done)));
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(policy ?? AskBeforeDestructive.Instance)
            .WithAudit(sink ?? InMemoryAuditSink.Shared).Build();
    }
}
