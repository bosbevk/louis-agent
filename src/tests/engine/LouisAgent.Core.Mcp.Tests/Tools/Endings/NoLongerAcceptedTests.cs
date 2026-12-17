using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Endings;

/// <summary>
/// Once a server's last list was refused, a call of its tools is told as one that wasn't sent, whatever the tool does
/// and whoever said yes to it, and the server hears nothing.
/// </summary>
public class NoLongerAcceptedTests
{
    private MadeUpServer _server = null!;
    private ServerConnection _connection = null!;
    private TestSlot _gate = null!;

    /// <summary>Starts a server, the way to it, and a slot that accepted its tools.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _server = await MadeUpServer.StartAsync();
        _server.Lists = _ => new ListToolsResult { Tools = [.. TestSlot.RightList] };
        _connection = _server.Connect();
        _gate = new TestSlot(TestSlot.RightHash);
        _gate.Take(TestSlot.RightList);
    }

    /// <summary>Ends all three.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _gate.DisposeAsync();
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
    }

    /// <summary>
    /// The model reads that a trusted read wasn't run, as it does of a tool that acts, and the turn goes on. A silence
    /// after the refusal changes nothing.
    /// </summary>
    [TestCase(true, 0)]
    [TestCase(false, 0)]
    [TestCase(true, 1)]
    public async Task ACallUnderARefusedList_DidNotRun(bool reads, int misses)
    {
        _gate.Take(TestSlot.OtherList);
        for (int miss = 0; miss < misses; miss++) _gate.Miss();

        CallsEnd end = await CallsEnd.OfAsync(_connection, acceptance: _gate.Slot, reads: reads);

        end.AssertNoLongerAccepted();
        Assert.That(_server.Requests, Is.Empty);
    }

    /// <summary>A server that is only silent still gets the calls: it may be back.</summary>
    [Test]
    public async Task ACallToASilentServer_IsSent()
    {
        _gate.Miss();

        CallsEnd end = await CallsEnd.OfAsync(_connection, acceptance: _gate.Slot);

        Assert.That(end.Read, Does.Contain("seen"));
    }

    /// <summary>A call a person said yes to isn't sent when the list was refused before it ran.</summary>
    [Test]
    public async Task AnApprovedCall_IsNotRun_OnceTheListIsRefused()
    {
        var tool = new ServerTool("gate", new Tool { Name = "turn" }, trusted: true, _connection, _gate.Slot,
            new TurnLimits(), NullLogger.Instance);
        var call = new FunctionCallContent("c1", "gate_turn", new Dictionary<string, object?>());
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        var agent = new AgentOnAServer(tool);
        AgentEngine engine = agent.Build(model);
        Conversation chat = engine.StartConversation();

        ToolApprovalRequestContent asked = (await ContentsOfAsync(engine.StreamPromptAsync(chat, "turn it")))
            .OfType<ToolApprovalRequestContent>().Single();
        engine.AnswerApproval(chat, asked.RequestId, ApprovalChoice.Approved);
        _gate.Take(TestSlot.OtherList);
        List<AIContent> wentOn = await ContentsOfAsync(engine.StreamAnswersAsync(chat));

        Assert.Multiple(() =>
        {
            Assert.That($"{wentOn.OfType<FunctionResultContent>().Single().Result}",
                Does.Contain("was NOT run").And.Contain("no longer the ones a person accepted"));
            Assert.That(wentOn.OfType<TextContent>().Select(text => text.Text), Does.Contain("done"));
            Assert.That(agent.Audit.Records.Last(record => record.Stage == AuditStage.Ended).Outcome,
                Is.EqualTo(AuditOutcome.Failed));
            Assert.That(_server.Requests, Is.Empty);
        });
    }

    /// <summary>Everything a turn streamed.</summary>
    private static async Task<List<AIContent>> ContentsOfAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        List<AIContent> contents = [];
        await foreach (ChatResponseUpdate update in turn) contents.AddRange(update.Contents);
        return contents;
    }
}
