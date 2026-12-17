using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Tests.Agent.Audit;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Testing.Replay;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.EngineTools;

/// <summary>
/// A tool a toolset hands over already made goes into the engine as it is, under its own name, with the recording and
/// the audit around it like any other, and one this process doesn't run is refused. An object that isn't a tool still
/// gives its public methods.
/// </summary>
public class ReadyToolsTests
{
    /// <summary>The trial the test records into and replays from.</summary>
    private const string Trial = "r1:a:1/t1";

    private ReplayFolder _folder = null!;

    /// <summary>Makes the test's replay folder.</summary>
    [SetUp]
    public void SetUp() => _folder = new ReplayFolder();

    /// <summary>Deletes the test's replay folder.</summary>
    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>A tool object whose method is a tool as the engine reads them.</summary>
    private sealed class PingTools
    {
        /// <summary>Answers.</summary>
        [System.ComponentModel.Description("Answers")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Ping() => "pong";
    }

    /// <summary>A made tool is in the engine under its own name, and nothing of its function's own members.</summary>
    [Test]
    public void AReadyTool_IsInTheEngine_UnderItsOwnName()
    {
        AIFunction ready = AIFunctionFactory.Create(() => "seen", "gate_look");

        AgentEngine engine = Engine(new FakeChatClient(), InMemoryAuditSink.Shared, ready);

        Assert.That(engine.Tools.Select(tool => tool.Name), Is.EquivalentTo(new[] { "GetToday", "gate_look" }));
    }

    /// <summary>A toolset that gives a made tool and an ordinary tool object has both.</summary>
    [Test]
    public void AReadyTool_BesideAnOrdinaryToolObject_BothAreRegistered()
    {
        AIFunction ready = AIFunctionFactory.Create(() => "seen", "gate_look");

        AgentEngine engine = Engine(new FakeChatClient(), InMemoryAuditSink.Shared, ready, new PingTools());

        Assert.That(engine.Tools.Select(tool => tool.Name),
            Is.EquivalentTo(new[] { "GetToday", "gate_look", "Ping" }));
    }

    /// <summary>
    /// A tool that runs elsewhere, at the model's provider or wherever a bare declaration is answered, would pass the
    /// policy and the audit untouched, so there is no engine with one.
    /// </summary>
    [TestCaseSource(nameof(ToolsRunElsewhere))]
    public void AToolTheProviderRuns_IsRefused_NamingIt(AITool elsewhere)
    {
        Assert.That(() => Engine(new FakeChatClient(), InMemoryAuditSink.Shared, elsewhere),
            Throws.InvalidOperationException
                .With.Message.Contains($"'{elsewhere.Name}'")
                .And.Message.Contains(elsewhere.GetType().Name)
                .And.Message.Contains("hand over an AIFunction"));
    }

    /// <summary>A tool the model's provider runs, and one that only says what it takes.</summary>
    private static IEnumerable<TestCaseData> ToolsRunElsewhere()
    {
        yield return new TestCaseData(new HostedWebSearchTool()).SetArgDisplayNames("hosted");
        AITool declaration = AIFunctionFactory.CreateDeclaration("gate_look", "Looks at the gate", default);
        yield return new TestCaseData(declaration).SetArgDisplayNames("declared");
    }

    /// <summary>
    /// A made tool is audited and recorded as the engine keeps every tool: its call is on the record, and played back
    /// from the recording it never reaches the tool again.
    /// </summary>
    [Test]
    public async Task AReadyTool_IsAuditedAndRecorded()
    {
        int runs = 0;
        AIFunction ready = AIFunctionFactory.Create(() =>
        {
            runs++;
            return "seen";
        }, "gate_look");
        var live = new FakeChatClient(_ => Calls("gate_look"), _ => Says("Seen."));
        var sink = new RecordingAuditSink();
        using (Flow(WebReplayMode.Record, model: false))
            await TurnAsync(Engine(live, sink, ready));

        var throwing = new FakeChatClient(_ => throw new InvalidOperationException("the model was called"));
        var replaySink = new RecordingAuditSink();
        using (Flow(WebReplayMode.Replay, model: true))
            await TurnAsync(Engine(throwing, replaySink, ready));

        Assert.Multiple(() =>
        {
            Assert.That(sink.Records.Select(record => record.Tool), Is.All.EqualTo("gate_look"));
            Assert.That(sink.Records, Is.Not.Empty, "the live call is on the record");
            Assert.That(runs, Is.EqualTo(1), "the replay never reached the tool");
            Assert.That(replaySink.Records.Select(record => record.Outcome),
                Is.EqualTo(new AuditOutcome?[] { AuditOutcome.PlayedBack }));
        });
    }

    /// <summary>An engine over these toolset objects and this model, keeping recordings in the test's store.</summary>
    private AgentEngine Engine(IChatClient client, IAuditSink audit, params object[] toolsets) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client, TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets(toolsets)
            .WithReplay(_folder.Store)
            .WithAudit(audit).Build();

    /// <summary>The session's replay for the duration of a block.</summary>
    private static IDisposable Flow(WebReplayMode web, bool model) =>
        SessionReplay.Use(new SessionReplay(web, Trial, model));

    /// <summary>One streamed turn.</summary>
    private static async Task TurnAsync(AgentEngine engine)
    {
        var history = engine.StartConversation();
        using (UsageScope.Begin(host: "test", session: "s1", turn: 1))
            await foreach (var _ in engine.StreamPromptAsync(history, "look"))
            {
            }
    }

    /// <summary>The model's call to a tool.</summary>
    private static ChatResponse Calls(string tool) =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call_1", tool)]));

    /// <summary>The model's answer in words.</summary>
    private static ChatResponse Says(string text) => new(new ChatMessage(ChatRole.Assistant, text));
}
