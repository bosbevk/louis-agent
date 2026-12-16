using System.Text;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// Every call goes through the audit: a read gets one record when it ends, an effect a start on the disk before it
/// runs and then its end, and a call the record can't take never runs, or never hands its result over.
/// </summary>
public class AuditedToolTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);

    private static readonly ToolEffect Read = new(ReadOnly: true, Destructive: false, Idempotent: true,
        OpenWorld: false);

    private static readonly ToolEffect Write = new(ReadOnly: false, Destructive: true, Idempotent: false,
        OpenWorld: false);

    private RecordingAuditSink _sink = null!;
    private int _runs;

    /// <summary>A sink that takes every record, and a tool that hasn't run.</summary>
    [SetUp]
    public void SetUp()
    {
        _sink = new RecordingAuditSink();
        _runs = 0;
    }

    /// <summary>
    /// A read that returns writes no start, and one end on the disk that says it ran, before its result is handed on.
    /// </summary>
    [Test]
    public async Task AReadThatReturns_WritesOnlyItsEnd_AndHandsTheResultOn()
    {
        object? result = await Audited(Tool("ReadFile", Read, () => "the file")).InvokeAsync(new());

        AuditEvent.ToolCall end = _sink.Records.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result?.ToString(), Does.Contain("the file"));
            Assert.That(end.Stage, Is.EqualTo(AuditStage.Ended));
            Assert.That(end.Outcome, Is.EqualTo(AuditOutcome.Ran));
            Assert.That(end.Tool, Is.EqualTo("ReadFile"));
            Assert.That(end.Effect, Is.EqualTo(new AuditEffect(true, false, true, false, EffectSource.Declared)));
            Assert.That(end.At, Is.EqualTo(Now));
        });
    }

    /// <summary>An effect writes its start before it runs, then its end, both one operation.</summary>
    [Test]
    public async Task AnEffectThatReturns_WritesItsStart_ThenItsEnd()
    {
        await Audited(Tool("WriteFile", Write, () => "written")).InvokeAsync(new());

        AuditEvent.ToolCall start = _sink.Records[0];
        AuditEvent.ToolCall end = _sink.Records[1];
        Assert.Multiple(() =>
        {
            Assert.That(_sink.Records, Has.Count.EqualTo(2));
            Assert.That(start.Stage, Is.EqualTo(AuditStage.Started));
            Assert.That(start.Outcome, Is.Null);
            Assert.That(end.Stage, Is.EqualTo(AuditStage.Ended));
            Assert.That(end.Outcome, Is.EqualTo(AuditOutcome.Ran));
            Assert.That(end.Operation, Is.EqualTo(start.Operation).And.Not.Empty);
        });
    }

    /// <summary>
    /// A tool whose method declared its effect is written as declared; a function no method of ours made carries
    /// none, so its line records the worst case and says it was assumed.
    /// </summary>
    [Test]
    public async Task AnEffectsSource_IsOnItsLine()
    {
        await Audited(Tool("ReadFile", Read, () => "the file")).InvokeAsync(new());
        await Audited(AIFunctionFactory.Create(() => "made elsewhere", "Elsewhere")).InvokeAsync(new());

        string[] lines = [.. _sink.Records.Select(record => Encoding.UTF8.GetString(AuditJson.BytesOf(record)))];
        Assert.Multiple(() =>
        {
            Assert.That(lines[0], Does.Contain("\"source\":\"declared\""));
            Assert.That(lines[^1],
                Does.Contain("\"destructive\":true,").And.Contain("\"openWorld\":true,\"source\":\"assumed\""));
        });
    }

    /// <summary>An effect's start is in the record before the tool's first line runs.</summary>
    [Test]
    public async Task AnEffectsStart_IsWrittenBeforeTheToolRuns()
    {
        int seenByTheTool = -1;
        AIFunction tool = Tool("WriteFile", Write, () =>
        {
            seenByTheTool = _sink.Records.Count;
            return "written";
        });

        await Audited(tool).InvokeAsync(new());

        Assert.That(seenByTheTool, Is.EqualTo(1));
    }

    /// <summary>
    /// What became of a call follows one rule: a read that throws failed and one cancelled was cancelled; an effect
    /// that throws or is cancelled is unknown, unless it said nothing was done. The tool's own exception comes through.
    /// </summary>
    [TestCase(true, typeof(InvalidOperationException), AuditOutcome.Failed)]
    [TestCase(true, typeof(OperationCanceledException), AuditOutcome.Cancelled)]
    [TestCase(true, typeof(EffectNotAppliedException), AuditOutcome.Failed)]
    [TestCase(false, typeof(InvalidOperationException), AuditOutcome.Unknown)]
    [TestCase(false, typeof(OperationCanceledException), AuditOutcome.Unknown)]
    [TestCase(false, typeof(TimeoutException), AuditOutcome.Unknown)]
    [TestCase(false, typeof(EffectNotAppliedException), AuditOutcome.Failed)]
    public void ACallThatThrows_EndsAsTheRuleSays(bool readOnly, Type thrown, AuditOutcome outcome)
    {
        Exception failure = Failure(thrown);
        AIFunction tool = Tool("Tool", readOnly ? Read : Write, () => throw failure);

        Exception? caught = Assert.CatchAsync(async () => await Audited(tool).InvokeAsync(new()));

        Assert.Multiple(() =>
        {
            Assert.That(caught, Is.SameAs(failure));
            Assert.That(_sink.Records.Last().Stage, Is.EqualTo(AuditStage.Ended));
            Assert.That(_sink.Records.Last().Outcome, Is.EqualTo(outcome));
        });
    }

    /// <summary>
    /// A sink that can't take a record stops a read before it runs, as it stops an effect, and the model reads that
    /// the audit is unavailable, never that the tool failed.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ASinkThatIsntReady_StopsTheCallBeforeItRuns(bool readOnly)
    {
        _sink.Ready = false;
        AIFunction tool = Tool("ListNotes", readOnly ? Read : Write, Counted);

        object? result = await Audited(tool).InvokeAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(_runs, Is.Zero);
            Assert.That(result, Does.StartWith("Audit unavailable.").And.Contain("ListNotes"));
        });
    }

    /// <summary>An effect whose start can't be written never runs, and the model reads why.</summary>
    [Test]
    public async Task AnEffectWhoseStartCantBeWritten_NeverRuns()
    {
        _sink.Fails = AuditStage.Started;

        object? result = await Audited(Tool("WriteFile", Write, Counted)).InvokeAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(_runs, Is.Zero);
            Assert.That(_sink.Records, Is.Empty);
            Assert.That(result, Does.StartWith("Audit unavailable.").And.Contain("WriteFile"));
        });
    }

    /// <summary>
    /// An effect that ran but whose end can't be written is told to the model as unknown and not to be repeated,
    /// never as failed, and its start stays unmatched for recovery to end.
    /// </summary>
    [Test]
    public async Task AnEffectWhoseEndCantBeWritten_IsUnknownToTheModel_AndItsStartStaysOpen()
    {
        _sink.Fails = AuditStage.Ended;

        object? result = await Audited(Tool("WriteFile", Write, () => "written")).InvokeAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Contain("WriteFile").And.Contain("unknown").And.Contain("Don't repeat"));
            Assert.That(result, Does.Not.Contain("written"));
            Assert.That(_sink.Records.Single().Stage, Is.EqualTo(AuditStage.Started));
        });
    }

    /// <summary>A read whose end can't be written hands the model no result, only that the audit is down.</summary>
    [Test]
    public async Task AReadWhoseEndCantBeWritten_WithholdsItsResult()
    {
        _sink.Fails = AuditStage.Ended;

        object? result = await Audited(Tool("ReadFile", Read, () => "the file")).InvokeAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.StartWith("Audit unavailable. The read's result was withheld"));
            Assert.That(result, Does.Not.Contain("the file"));
            Assert.That(_sink.Records, Is.Empty);
        });
    }

    /// <summary>
    /// A call the record takes no line for leaves the sink's reason in the log, beside the tool's name: one that never
    /// ran, an effect whose start fails, and a read's and an effect's end that fails.
    /// </summary>
    [TestCase(false, null, true, "the audit can't take a record")]
    [TestCase(true, AuditStage.Started, false, "the record couldn't be written")]
    [TestCase(true, AuditStage.Ended, true, "the record couldn't be written")]
    [TestCase(true, AuditStage.Ended, false, "the record couldn't be written")]
    [NonParallelizable]
    public async Task ACallTheRecordTookNoLineFor_LeavesTheReasonInTheLog(bool ready, AuditStage? fails,
        bool readOnly, string reason)
    {
        (_sink.Ready, _sink.Fails) = (ready, fails);
        AIFunction tool = Audited(Tool("ListNotes", readOnly ? Read : Write, Counted));

        string logged = await LoggedAsync(async () => await tool.InvokeAsync(new()));

        Assert.That(logged, Does.Contain($"[WARN] The audit record took no line for ListNotes ({reason})"));
    }

    /// <summary>A refused tool whose refusal can't be written leaves the sink's reason in the log too.</summary>
    [Test]
    [NonParallelizable]
    public async Task ARefusalTheRecordTookNoLineFor_LeavesTheReasonInTheLog()
    {
        _sink.FailsDecision = DecisionKind.Refused;
        var refused = new RefusedTool(Audited(Tool("SendMail", Write, Counted)), DecisionKind.Refused);

        string logged = await LoggedAsync(async () => await refused.InvokeAsync(new()));

        Assert.That(logged,
            Does.Contain("[WARN] The audit record took no line for SendMail (the decision couldn't be written)"));
    }

    /// <summary>A record names the session, turn and host of the turn it ran in.</summary>
    [Test]
    public async Task ARecord_NamesTheTurnItRanIn()
    {
        using (UsageScope.Begin(host: "api", session: "s-1", turn: 3))
            await Audited(Tool("ReadFile", Read, () => "the file")).InvokeAsync(new());

        AuditEvent.ToolCall end = _sink.Records.Single();
        Assert.Multiple(() =>
        {
            Assert.That(end.Session, Is.EqualTo("s-1"));
            Assert.That(end.Turn, Is.EqualTo(3));
            Assert.That(end.Host, Is.EqualTo("api"));
        });
    }

    /// <summary>The tool under test, audited through the test's sink, its clock fixed.</summary>
    private AIFunction Audited(AIFunction tool) =>
        (AIFunction)AuditedTool.Around(tool, _sink, AuditHashKey.Process, new HostLimits(), new FakeTimeProvider(Now));

    /// <summary>What the run writes in the log, as a host's console shows it.</summary>
    private static async Task<string> LoggedAsync(Func<Task> run)
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            await run();
        }
        finally
        {
            Console.SetError(original);
        }

        return stderr.ToString();
    }

    /// <summary>A failure of the kind named, as a tool would throw it.</summary>
    private static Exception Failure(Type kind) =>
        kind.Name switch
        {
            nameof(EffectNotAppliedException) => new EffectNotAppliedException("nothing was done"),
            nameof(OperationCanceledException) => new OperationCanceledException("it was stopped"),
            nameof(TimeoutException) => new TimeoutException("it took too long"),
            _ => new InvalidOperationException("it went wrong")
        };

    /// <summary>A tool that counts its runs.</summary>
    private string Counted()
    {
        _runs++;
        return "ran";
    }

    /// <summary>A tool by this name that declares this effect, as a pack's method does.</summary>
    private static AIFunction Tool(string name, ToolEffect effect, Func<string> body)
    {
        var options = new AIFunctionFactoryOptions
        {
            Name = name,
            AdditionalProperties = new Dictionary<string, object?> { [ToolEffect.Key] = effect }
        };
        return AIFunctionFactory.Create(body, options);
    }
}
