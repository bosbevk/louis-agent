using LouisAgent.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Toolsets;
using System.Diagnostics;
using System.Text;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Agent.Turns.Guards;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns;

/// <summary>
/// A turn's pipeline: a tool that keeps failing leaves the model to answer, and the turn's trace has a span per model
/// request and per tool call, with nothing of the conversation on them. An <see cref="ActivityListener"/> stands in for
/// an exporter.
/// </summary>
public class ChatPipelineTests
{
    /// <summary>
    /// The operation tag every GenAI span carries, read rather than the span's name, which also names its target.
    /// </summary>
    private const string Operation = "gen_ai.operation.name";

    /// <summary>One failing round more than Microsoft.Extensions.AI allows in a row by default.</summary>
    private const int FailingRounds = 4;

    /// <summary>The test's own root span, so each test reads only its own trace.</summary>
    private static readonly ActivitySource TestSource = new("louis-agent.core.tests.chat-pipeline");

    /// <summary>The GenAI tags that would carry the conversation, which no span may hold.</summary>
    private static readonly string[] ContentTags =
    [
        "gen_ai.input.messages", "gen_ai.output.messages", "gen_ai.system_instructions",
        "gen_ai.tool.call.arguments", "gen_ai.tool.call.result",
    ];

    /// <summary>An engine on the fake model with the file tools, recording into the sink given.</summary>
    private static AgentEngine Engine(IChatClient client, IUsageSink sink) =>
        Builder(client).WithToolsets(TestPaths.Toolsets(TestPaths.Agent(), [TestToolset.Files.Wire()]))
            .WithUsage(sink).Build();

    /// <summary>
    /// An engine's builder on the fake model, its tools still to be named, under the limits given or the defaults.
    /// </summary>
    private static AgentEngineBuilder Builder(IChatClient client, EngineLimits? limits = null) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client, TestPaths.Agent(),
            limits ?? new EngineLimits()).WithAudit(InMemoryAuditSink.Shared);

    /// <summary>The model asks to read one file.</summary>
    private static ChatResponse Read(string relative, string callId) =>
        new(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent(callId, "ReadWorkspaceFile",
                new Dictionary<string, object?> { ["relativePath"] = relative })
        ]));

    /// <summary>The model says something.</summary>
    private static ChatResponse Say(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>
    /// Runs a turn under a root span and returns the spans of that trace only, so parallel tests don't mix.
    /// </summary>
    private static async Task<(Activity Root, List<Activity> Spans)> Trace(AgentEngine engine, string prompt,
        bool streamed)
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                lock (spans) spans.Add(a);
            },
        };
        ActivitySource.AddActivityListener(listener);

        using var root = TestSource.StartActivity("test turn")!;
        using (UsageScope.Begin())
        {
            if (streamed)
                await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), prompt))
                {
                }
            else
                await engine.ProcessPromptAsync(engine.StartConversation(), prompt);
        }

        return (root, TheTurns(root, spans));
    }

    /// <summary>The spans of this turn's trace, read under the list's lock in a step of its own.</summary>
    private static List<Activity> TheTurns(Activity root, List<Activity> spans)
    {
        lock (spans) return spans.Where(a => a.TraceId == root.TraceId).ToList();
    }

    /// <summary>The spans whose GenAI operation is the one named.</summary>
    private static List<Activity> WithOperation(IEnumerable<Activity> spans, string operation) =>
        spans.Where(a => a.GetTagItem(Operation) as string == operation).ToList();

    /// <summary>A file in the workspace for the model to read; the test deletes it.</summary>
    private static string WriteFile(string content, out string relative, string prefix = "trace")
    {
        relative = $"{prefix}-{Guid.NewGuid():N}.txt";
        string path = Path.Combine(TestPaths.RepoRoot, relative);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>The model opens the till, under this round's call id.</summary>
    private static ChatResponse OpenTill(int round) =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent($"call_{round}", nameof(TillTools.Open))]));

    /// <summary>One turn's answer, read whole or streamed.</summary>
    private static async Task<string> AnswerAsync(AgentEngine engine, string prompt, bool streamed)
    {
        if (!streamed) return await engine.ProcessPromptAsync(engine.StartConversation(), prompt);

        var answer = new StringBuilder();
        await foreach (var update in engine.StreamPromptAsync(engine.StartConversation(), prompt))
            answer.Append(update.Text);
        return answer.ToString();
    }

    /// <summary>
    /// A tool that fails round after round doesn't end the turn: the model reads each failure, then answers.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AToolThatKeepsFailing_LeavesTheModelToAnswer(bool streamed)
    {
        var rounds = Enumerable.Range(1, FailingRounds).ToList();
        var client = new FakeChatClient([
            .. rounds.Select<int, Func<IList<ChatMessage>, ChatResponse>>(round => _ => OpenTill(round)),
            _ => Say("The till won't open.")
        ]);
        var engine = Builder(client).WithToolsets([new TillTools()]).Build();

        string? answer = null;
        Assert.DoesNotThrowAsync(async () => answer = await AnswerAsync(engine, "open the till", streamed),
            "the tool's failures ended the turn");

        var read = client.Requests[^1].Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>()
            .Select(result => $"{result.CallId}: {result.Result}");
        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo("The till won't open."));
            Assert.That(read, Is.EqualTo(rounds.Select(round =>
                $"call_{round}: Error: Function failed. Exception: the till jammed, try {round}")));
        });
    }

    /// <summary>
    /// The highest tool round count that can be set still builds an engine, and a tool that fails once still leaves
    /// the model to answer.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task TheHighestToolRounds_StillBuildsAndLeavesTheModelToAnswer(bool streamed)
    {
        var client = new FakeChatClient(_ => OpenTill(1), _ => Say("The till won't open."));
        var limits = new EngineLimits { Turns = new TurnLimits { ToolRounds = int.MaxValue } };

        var engine = Builder(client, limits).WithToolsets([new TillTools()]).Build();

        string? answer = null;
        Assert.DoesNotThrowAsync(async () => answer = await AnswerAsync(engine, "open the till", streamed));
        Assert.That(answer, Is.EqualTo("The till won't open."));
    }

    /// <summary>
    /// One span per model request and one per tool call, every one under the turn's span, whole and streamed.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task Turn_MakesOneChatSpanPerRequestAndOneToolSpanPerCall(bool streamed)
    {
        string path = WriteFile("a small file", out string relative);
        try
        {
            var client = new FakeChatClient(
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    .. Read(relative, "call_1").Messages[0].Contents, .. Read(relative, "call_2").Messages[0].Contents,
                ])),
                _ => Say("Read it twice."));

            var (root, spans) = await Trace(Engine(client, new ListUsageSink()), "read it twice", streamed);

            var chats = WithOperation(spans, "chat");
            var tools = WithOperation(spans, "execute_tool");
            // The turn's own span is the loop: under an invoke_agent, MEAI opens no orchestrate_tools.
            var loop = WithOperation(spans, "invoke_agent").Single();
            Assert.That(chats, Has.Count.EqualTo(2));
            Assert.That(chats.Select(a => a.Kind), Is.All.EqualTo(ActivityKind.Client));
            Assert.That(tools.Select(a => (string?)a.GetTagItem("gen_ai.tool.name")),
                Is.All.EqualTo("ReadWorkspaceFile"));
            Assert.That(tools.Select(a => (string?)a.GetTagItem("gen_ai.tool.call.id")),
                Is.EquivalentTo(new[] { "call_1", "call_2" }));
            Assert.That(chats.Concat(tools).Select(a => a.ParentId), Is.All.EqualTo(loop.Id),
                "the loop's span holds every request and call");
            Assert.That(loop.ParentId, Is.EqualTo(root.Id));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A summary of an oversized result is a model request too: its span sits under the call it summarises, and the
    /// traces and the ledger count the same requests.
    /// </summary>
    [Test]
    public async Task Turn_SummaryIsATracedRequestToo()
    {
        string path = WriteFile(new string('x', new TurnLimits().ToolResultCharacters + 1), out string relative);
        try
        {
            var sink = new ListUsageSink();
            var client = new FakeChatClient(_ => Read(relative, "call_1"), _ => Say("a file full of x"),
                _ => Say("It's all x."));

            var (_, spans) = await Trace(Engine(client, sink), "what is in the file?", streamed: false);

            var chats = WithOperation(spans, "chat");
            var tool = WithOperation(spans, "execute_tool").Single();
            Assert.That(chats, Has.Count.EqualTo(3));
            Assert.That(chats.Count(a => a.ParentId == tool.Id), Is.EqualTo(1),
                "the summary's span sits under the call it summarises");
            Assert.That(chats, Has.Count.EqualTo(sink.Records.Count),
                "the traces and the ledger count the same requests");
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// No span carries a word of the conversation, the file's name and content included, even with the capture
    /// variable on for the whole process.
    /// </summary>
    [Test]
    public async Task Turn_SpansCarryNoConversation_EvenWithTheCaptureVariableOn()
    {
        Assert.That(new OpenTelemetryChatClient(new FakeChatClient()).EnableSensitiveData, Is.True,
            "the capture variable is on for this process (TelemetryCapture)");

        string[] markers = ["MARKER-USER-WORDS", "MARKER-FILE-NAME", "MARKER-FILE-CONTENT", "MARKER-REPLY"];
        string path = WriteFile($"MARKER-FILE-CONTENT{new string('x', new TurnLimits().ToolResultCharacters + 1)}",
            out string relative, "MARKER-FILE-NAME");
        try
        {
            var client = new FakeChatClient(_ => Read(relative, "call_1"), _ => Say("a summary"),
                _ => Say("MARKER-REPLY"));

            var (_, spans) = await Trace(Engine(client, new ListUsageSink()), "MARKER-USER-WORDS: what is in the file?",
                streamed: false);

            Assert.That(WithOperation(spans, "chat"), Is.Not.Empty);
            Assert.That(WithOperation(spans, "execute_tool"), Is.Not.Empty);
            Assert.That(spans.SelectMany(a => a.TagObjects).Select(t => t.Key), Does.Not.Contain(ContentTags[0]).And.Not
                .Contain(ContentTags[1])
                .And.Not.Contain(ContentTags[2]).And.Not.Contain(ContentTags[3]).And.Not.Contain(ContentTags[4]));
            var values = spans.SelectMany(a => a.TagObjects.Select(t => t.Value)
                .Concat(a.Events.SelectMany(e => e.Tags.Select(t => t.Value)))).Select(v => v?.ToString() ?? "");
            foreach (string marker in markers)
                Assert.That(values, Has.None.Contain(marker), $"no span carries {marker}");
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A till that never opens, each failure saying which try it was.</summary>
    private sealed class TillTools
    {
        /// <summary>How often it was tried.</summary>
        private int _tries;

        /// <summary>Always fails.</summary>
        [System.ComponentModel.Description("Opens the till.")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Open() => throw new InvalidOperationException($"the till jammed, try {++_tries}");
    }
}
