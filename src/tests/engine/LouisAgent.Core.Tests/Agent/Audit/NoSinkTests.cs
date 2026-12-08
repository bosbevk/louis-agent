using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// An engine runs a tool only when it keeps an audit record: with no sink it refuses a read and an effect alike,
/// before either runs, and the model reads that the audit is unavailable, never that the tool failed.
/// </summary>
public class NoSinkTests
{
    /// <summary>A read and an effect, each counting its runs.</summary>
    private sealed class CountedTools
    {
        /// <summary>How many times either ran.</summary>
        internal int Runs { get; private set; }

        /// <summary>Reads a note.</summary>
        [System.ComponentModel.Description("Reads a note")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string ReadNote()
        {
            Runs++;
            return "the note";
        }

        /// <summary>Writes a note.</summary>
        [System.ComponentModel.Description("Writes a note")]
        [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
        public string WriteNote()
        {
            Runs++;
            return "written";
        }
    }

    /// <summary>
    /// An engine built with no sink named keeps no record, so neither call runs, and each result says the audit is
    /// unavailable, by the tool's name.
    /// </summary>
    [Test]
    public async Task WithNoSinkNamed_NeitherARead_NorAnEffect_Runs()
    {
        var tools = new CountedTools();
        var model = ModelCallingBoth();
        AgentEngine engine = Engine(model, tools).Build();

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note, then write it");

        List<string> results = ResultsTheModelRead(model);
        Assert.Multiple(() =>
        {
            Assert.That(tools.Runs, Is.Zero);
            Assert.That(results, Has.Count.EqualTo(2));
            Assert.That(results, Has.All.StartsWith("Audit unavailable."));
            Assert.That(results[0], Does.Contain("ReadNote"));
            Assert.That(results[1], Does.Contain("WriteNote"));
        });
    }

    /// <summary>With a sink, both run, and each is in its record.</summary>
    [Test]
    public async Task WithASink_BothRun_AndAreRecorded()
    {
        var tools = new CountedTools();
        var sink = new RecordingAuditSink();
        AgentEngine engine = Engine(ModelCallingBoth(), tools).WithAudit(sink).Build();

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note, then write it");

        Assert.Multiple(() =>
        {
            Assert.That(tools.Runs, Is.EqualTo(2));
            Assert.That(sink.Records.Where(record => record.Stage == AuditStage.Ended).Select(record => record.Tool),
                Is.EqualTo(new[] { "ReadNote", "WriteNote" }));
        });
    }

    /// <summary>
    /// A record is timed by the real clock, never the agent's own, so an agent clock that can't be read, as a replay's
    /// is when its recording never read the time, stops no call and keeps none out of the record.
    /// </summary>
    [Test]
    public async Task AnAgentClockThatCantBeRead_StopsNoCall_AndEachIsRecorded()
    {
        var tools = new CountedTools();
        var sink = new RecordingAuditSink();
        AgentEngine engine = Engine(ModelCallingBoth(), tools).WithClock(new UnreadableClock()).WithAudit(sink).Build();

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note, then write it");

        Assert.Multiple(() =>
        {
            Assert.That(tools.Runs, Is.EqualTo(2));
            Assert.That(sink.Records.Count(record => record.Stage == AuditStage.Ended), Is.EqualTo(2));
        });
    }

    /// <summary>A clock that refuses to be read, as a replay's does when its recording never read the time.</summary>
    private sealed class UnreadableClock : TimeProvider
    {
        /// <summary>Refuses.</summary>
        public override DateTimeOffset GetUtcNow() => throw new InvalidOperationException("no time was recorded");
    }

    /// <summary>An engine over these tools, its sink not yet named.</summary>
    private static AgentEngineBuilder Engine(IChatClient model, CountedTools tools) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), model, TestPaths.Agent(),
            new EngineLimits()).WithToolsets([tools]);

    /// <summary>A model that calls the read, then the effect, then answers.</summary>
    private static FakeChatClient ModelCallingBoth() =>
        new(
            _ => Calls(new FunctionCallContent("call_1", "ReadNote")),
            _ => Calls(new FunctionCallContent("call_2", "WriteNote")),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));

    /// <summary>A reply holding this tool call.</summary>
    private static ChatResponse Calls(FunctionCallContent call) =>
        new(new ChatMessage(ChatRole.Assistant, [call]));

    /// <summary>What each call handed the model, in the order the calls were made.</summary>
    private static List<string> ResultsTheModelRead(FakeChatClient model) =>
        model.Requests.Last().Messages
            .SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>()
            .Select(result => result.Result?.ToString() ?? "")
            .ToList();
}
