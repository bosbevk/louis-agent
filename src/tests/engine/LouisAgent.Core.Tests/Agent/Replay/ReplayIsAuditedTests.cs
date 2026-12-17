using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Replay;
using LouisAgent.Core.Audit.Hashing;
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

namespace LouisAgent.Core.Tests.Agent.Replay;

/// <summary>
/// A call played back from a recording never runs, so its record says it was played back, names the recording, and
/// is the call's only record: nothing was started that could be left open.
/// </summary>
public class ReplayIsAuditedTests
{
    /// <summary>The trial the test records into and replays from.</summary>
    private const string Trial = "r1:a:1/t1";

    /// <summary>A fresh replay folder for each test.</summary>
    private ReplayFolder _folder = null!;

    /// <summary>Makes the test's replay folder.</summary>
    [SetUp]
    public void SetUp() => _folder = new ReplayFolder();

    /// <summary>Deletes the test's replay folder.</summary>
    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>An effect that writes a note, or, once the run is recorded, fails the test if it is ever run.</summary>
    private sealed class NoteTools(bool refuse)
    {
        /// <summary>How many times it ran.</summary>
        internal int Runs { get; private set; }

        /// <summary>Writes a note.</summary>
        [System.ComponentModel.Description("Writes a note")]
        [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
        public string WriteNote()
        {
            Runs++;
            if (refuse) throw new InvalidOperationException("the tool was run on a replay");
            return "written";
        }
    }

    /// <summary>
    /// A replayed turn plays the effect back from its recording, never reaching the tool, and the audit holds one
    /// ended record for it, played back, naming the trial, with no start before it.
    /// </summary>
    [Test]
    public async Task APlayedBackCall_IsOneEndedRecord_NamingTheTrial_AndTheToolIsNeverRun()
    {
        var live = new FakeChatClient(_ => CallsWriteNote(), _ => Say("Written."));
        using (Flow(WebReplayMode.Record, model: false))
            await TurnAsync(Engine(live, new NoteTools(refuse: false), InMemoryAuditSink.Shared));

        var refusing = new NoteTools(refuse: true);
        var sink = new RecordingAuditSink();
        var throwing = new FakeChatClient(_ => throw new InvalidOperationException("the model was called"));
        using (Flow(WebReplayMode.Replay, model: true))
            await TurnAsync(Engine(throwing, refusing, sink));

        var records = sink.Records.Select(record => (record.Tool, record.Stage, record.Outcome, record.Recording));
        (string, AuditStage, AuditOutcome?, string?) playedBack =
            ("WriteNote", AuditStage.Ended, AuditOutcome.PlayedBack, Trial);
        Assert.Multiple(() =>
        {
            Assert.That(refusing.Runs, Is.Zero, "the tool was never reached");
            Assert.That(records, Is.EqualTo(new[] { playedBack }));
        });
    }

    /// <summary>
    /// An effect cut off on the live run is recorded there as unknown, and its replay is still recorded as played back,
    /// handing on the same text.
    /// </summary>
    [Test]
    public async Task AnEffectCutOffWhenRecorded_StillPlaysBack_WithTheSameText()
    {
        var sink = new RecordingAuditSink();
        AIFunction cutOff = AIFunctionFactory.Create(() =>
        {
            EffectOutcome.ReportUnknown();
            return "step 1 of 3 done";
        }, "RunScript");
        var audited = new AuditedTool(new RecordedTool(cutOff, _folder.Store), sink, AuditHashKey.Process,
            new HostLimits(), TimeProvider.System);

        object? live, replayed;
        using (Flow(WebReplayMode.Record, model: false)) live = await audited.InvokeAsync(new AIFunctionArguments());
        using (Flow(WebReplayMode.Replay, model: true)) replayed = await audited.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(sink.Records.Select(record => record.Outcome),
                Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown, AuditOutcome.PlayedBack }));
            Assert.That($"{live}", Is.EqualTo("step 1 of 3 done"));
            Assert.That($"{replayed}", Is.EqualTo("step 1 of 3 done"));
        });
    }

    /// <summary>
    /// A call the recording never saw is a miss: nothing is played back and the tool isn't run, so its one record
    /// says it failed, never that it was played back, and still names the recording it was looked for in.
    /// </summary>
    [Test]
    public async Task ACallTheRecordingNeverSaw_IsOneFailedRecord_NeverPlayedBack()
    {
        var refusing = new NoteTools(refuse: true);
        var sink = new RecordingAuditSink();
        var recorded = new RecordedTool(AIFunctionFactory.Create(refusing.WriteNote), _folder.Store);
        var audited = new AuditedTool(recorded, sink, AuditHashKey.Process, new HostLimits(), TimeProvider.System);

        using (Flow(WebReplayMode.Replay, model: true))
            Assert.CatchAsync<ToolReplayMissException>(async () =>
                await audited.InvokeAsync(new AIFunctionArguments()));

        var records = sink.Records.Select(record => (record.Stage, record.Outcome, record.Recording));
        (AuditStage, AuditOutcome?, string?) missed = (AuditStage.Ended, AuditOutcome.Failed, Trial);
        Assert.Multiple(() =>
        {
            Assert.That(refusing.Runs, Is.Zero, "the tool was never reached");
            Assert.That(records, Is.EqualTo(new[] { missed }));
        });
    }

    /// <summary>
    /// An engine over these tools and this model, keeping recordings in the test's store, and this audit.
    /// </summary>
    private AgentEngine Engine(IChatClient client, NoteTools tools, IAuditSink audit) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client, TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([tools])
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
            await foreach (var _ in engine.StreamPromptAsync(history, "write the note"))
            {
            }
    }

    /// <summary>The model's call to write the note.</summary>
    private static ChatResponse CallsWriteNote() =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call_1", "WriteNote")]));

    /// <summary>The model's answer in words.</summary>
    private static ChatResponse Say(string text) => new(new ChatMessage(ChatRole.Assistant, text));
}
