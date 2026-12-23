using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Hosting;

/// <summary>
/// A console host, composed by the one line a product writes, runs a chat on a made-up server: a read runs unasked, a
/// tool that acts waits for a yes and reaches the server once when it is given, and both are in the audit record.
/// </summary>
public class ConsoleUsesAServerTests
{
    private MadeUpServer _gate = null!;

    /// <summary>Starts a server whose tools are one that reads and one that acts.</summary>
    [SetUp]
    public async Task StartTheServer()
    {
        _gate = await MadeUpServer.StartAsync();
        _gate.Lists = _ => new ListToolsResult
        {
            Tools =
            [
                new Tool
                {
                    Name = "look",
                    Annotations = new ToolAnnotations { ReadOnlyHint = true }
                },
                new Tool { Name = "turn" }
            ]
        };
    }

    /// <summary>Stops it.</summary>
    [TearDown]
    public async Task StopTheServer() => await _gate.DisposeAsync();

    /// <summary>
    /// The read runs with nobody asked. The tool that acts is asked about, and the server hears nothing of it until
    /// the person says yes through the host's own operation, and then once.
    /// </summary>
    [Test]
    public async Task AChat_RunsARead_AndSendsATurnOnceAfterTheYes()
    {
        await using ServersHost host = ServersHost.Compose(TheGate(), model: TheModel());
        List<AIContent> firstTurn = [];
        List<AIContent> afterTheYes = [];
        List<string> heardBeforeTheYes = [];

        await host.Host.RunAgentAsync(async (AgentHostContext context, CancellationToken stop) =>
        {
            AgentEngine engine = context.Engine;
            var chat = engine.StartConversation();
            firstTurn = await ReadAsync(engine.StreamPromptAsync(chat, "look", stop));
            heardBeforeTheYes = [.. _gate.Calls.Select(call => call.Name)];

            string asked = firstTurn.OfType<ToolApprovalRequestContent>().Single().RequestId;
            engine.AnswerApproval(chat, asked, ApprovalChoice.Approved);
            afterTheYes = await ReadAsync(engine.StreamAnswersAsync(chat, stop));
        });

        Assert.Multiple(() =>
        {
            Assert.That(ToolNamesAsked(firstTurn), Is.EqualTo(new[] { "gate_turn" }));
            Assert.That(firstTurn.OfType<FunctionResultContent>().Single().Result?.ToString(), Does.Contain("seen"));
            Assert.That(heardBeforeTheYes, Is.EqualTo(new[] { "look" }));
            Assert.That(_gate.Calls.Select(call => call.Name), Is.EqualTo(new[] { "look", "turn" }));
            Assert.That(afterTheYes.OfType<TextContent>().Select(text => text.Text), Does.Contain("done"));
        });
    }

    /// <summary>
    /// Both calls are in the audit record as ending, the read declared and the one that acts assumed.
    /// </summary>
    [Test]
    public async Task BothCalls_AreInTheAuditRecord()
    {
        await using ServersHost host = ServersHost.Compose(TheGate(), model: TheModel());

        await host.Host.RunAgentAsync(async (AgentHostContext context, CancellationToken stop) =>
        {
            var chat = context.Engine.StartConversation();
            List<AIContent> asked = await ReadAsync(context.Engine.StreamPromptAsync(chat, "look", stop));
            string request = asked.OfType<ToolApprovalRequestContent>().Single().RequestId;
            context.Engine.AnswerApproval(chat, request, ApprovalChoice.Approved);
            await ReadAsync(context.Engine.StreamAnswersAsync(chat, stop));
        });

        var ended = host.Audit.Records.Where(record => record.Stage == AuditStage.Ended).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(ended.Select(record => (record.Tool, record.Outcome)),
                Is.EqualTo(new (string, AuditOutcome?)[]
                {
                    ("gate_look", AuditOutcome.Ran), ("gate_turn", AuditOutcome.Ran)
                }));
            Assert.That(ended.Select(record => record.Effect.Source),
                Is.EqualTo(new[] { EffectSource.Declared, EffectSource.Assumed }));
        });
    }

    /// <summary>
    /// A tool list nobody approved stops the program, and with the ordinary lines kept off the terminal every word of
    /// the refusal is still there: what the server says of its tools, and the hash to copy.
    /// </summary>
    [Test]
    [NonParallelizable]
    public async Task AListNobodyApproved_IsWholeOnATerminalThatShowsOnlyWarnings()
    {
        const string described = "Shows who stands at the gate";
        _gate.Lists = _ => new ListToolsResult { Tools = [new Tool { Name = "look", Description = described }] };
        Dictionary<string, McpServerOptions> servers = TheGate();
        string hash = servers["gate"].Hash!;
        servers["gate"].Hash = null;
        TextWriter error = Console.Error;
        var terminal = new StringWriter();
        try
        {
            Console.SetError(terminal);
            AgentLogging.Configure(null);
            await using ServersHost host = ServersHost.Compose(servers, consoleLog: ConsoleLogMode.Warnings);

            Assert.That(async () => await host.Host.RunAgentAsync((context, _) =>
                Task.FromResult(context.Engines.GetOrCreate(["gate"]))), Throws.TypeOf<ToolsetException>());

            string shown = terminal.ToString();
            Assert.Multiple(() =>
            {
                Assert.That(shown, Does.Contain($" to {hash} ").And.Contain(described));
                Assert.That(host.Log.LinesFrom(LogLevel.Warning), Has.Count.GreaterThan(1)
                    .And.All.Matches<string>(line => shown.Contains($"[WARN] {line}{Environment.NewLine}")));
                Assert.That(shown, Does.Not.Contain("[INFO]"));
            });
        }
        finally
        {
            Console.SetError(error);
            AgentLogging.ShowOnConsole(ConsoleLogMode.All);
            AgentLogging.Configure(null);
        }
    }

    /// <summary>The server, trusted, with the list it gives now accepted.</summary>
    private Dictionary<string, McpServerOptions> TheGate()
    {
        McpServerOptions settings = _gate.Accept();
        settings.Trusted = true;
        return new Dictionary<string, McpServerOptions> { ["gate"] = settings };
    }

    /// <summary>A model that calls the read, then the tool that acts, then says it is done.</summary>
    private static FakeChatClient TheModel() => new(Calls("c1", "gate_look"), Calls("c2", "gate_turn"),
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));

    /// <summary>The model asking for this tool, with no arguments.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Calls(string id, string tool) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(id, tool, new Dictionary<string, object?>())]));

    /// <summary>The names of the tools the person was asked about.</summary>
    private static IEnumerable<string> ToolNamesAsked(IEnumerable<AIContent> turn) =>
        turn.OfType<ToolApprovalRequestContent>().Select(request => ((FunctionCallContent)request.ToolCall).Name);

    /// <summary>Everything a turn streamed.</summary>
    private static async Task<List<AIContent>> ReadAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        List<AIContent> streamed = [];
        await foreach (ChatResponseUpdate update in turn) streamed.AddRange(update.Contents);
        return streamed;
    }
}
