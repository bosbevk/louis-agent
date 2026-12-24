using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Tests.Agent.Audit;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// A refused call is on the record before the model hears of it: one decision line, saying whether the policy refused
/// it or a visitor may approve nothing, its arguments kept as the call's own line would keep them, and no call line.
/// </summary>
public class RefusedToolTests
{
    /// <summary>A configured key of 48 bytes, so a visitor's process key can be told from it.</summary>
    private static readonly string Key =
        Convert.ToBase64String(Enumerable.Range(0, 48).Select(at => (byte)at).ToArray());

    private RecordingAuditSink _sink = null!;
    private AgentOptions _options = null!;

    /// <summary>A sink that keeps every line, and settings that name the audit's key.</summary>
    [SetUp]
    public void SetUp()
    {
        _sink = new RecordingAuditSink();
        _options = TestPaths.Agent();
        _options.AuditHashKey = Key;
    }

    /// <summary>
    /// The audit around a tool is found through each wrapper a turn puts around it: the chat's frozen copy, a
    /// refusal, Microsoft's mark for approval, and ours for a tool that is asked about every time.
    /// </summary>
    [TestCaseSource(nameof(Wrappers))]
    public void TheAudit_IsFoundThroughEachWrapperAroundIt(Func<AIFunction, AIFunction> wrap)
    {
        var audited = new AuditedTool(AIFunctionFactory.Create(() => "sent", "Send"), _sink, AuditHashKey.Process,
            new HostLimits(), new FakeTimeProvider());

        AuditedTool? found = AuditedTool.Inside(wrap(new FrozenTool(audited, _ => true)));

        Assert.That(found, Is.SameAs(audited));
    }

    /// <summary>
    /// A call the policy refuses writes one decision line, naming the policy, the call and the turn, its readable
    /// argument kept under the configured key, and no call line, since the tool never ran.
    /// </summary>
    [Test]
    public async Task ARefusedCall_WritesOneDecisionLine_AndNoCallLine()
    {
        AgentEngine engine = Engine(new Always(ToolApproval.Refuse));

        using (UsageScope.Begin(host: "api", session: "s-1", turn: 2))
            await engine.ProcessPromptAsync(engine.StartConversation(), "send hello");

        Assert.That(_sink.Decisions, Has.Count.EqualTo(1), "a refused call writes one decision line");
        AuditEvent.Decision line = _sink.Decisions[0];
        Assert.Multiple(() =>
        {
            Assert.That(_sink.Records, Is.Empty, "a refused call has no call line");
            Assert.That((line.Decided, line.Tool, line.Call), Is.EqualTo((DecisionKind.Refused, "Send", "c1")));
            Assert.That((line.Session, line.Turn, line.Host), Is.EqualTo(("s-1", (int?)2, "api")));
            Assert.That(line.Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(Always))));
            Assert.That(line.Arguments, Is.EqualTo(new[] { new AuditArgument("note", AuditValueKind.Text, "hello") }));
            Assert.That(line.HashKeyId, Is.EqualTo(AuditHashKey.Of(_options).Id));
        });
    }

    /// <summary>
    /// A call the policy would ask about, in a visitor's turn, is recorded as refused to a visitor, every value of it
    /// hashed under the key made for this process.
    /// </summary>
    [Test]
    public async Task AVisitorsAsk_IsRecordedAsRefusedToAVisitor_ItsValuesHashedUnderTheProcessKey()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        using (TurnIdentity.Use(new TurnIdentity("guesthouse", IsDemonstration: true) { IsVisitor = true }))
            await engine.ProcessPromptAsync(engine.StartConversation(), "send hello");

        Assert.That(_sink.Decisions, Has.Count.EqualTo(1), "a visitor's refused ask writes one decision line");
        AuditEvent.Decision line = _sink.Decisions[0];
        AuditArgument note = line.Arguments!.Single();
        Assert.Multiple(() =>
        {
            Assert.That(_sink.Records, Is.Empty);
            Assert.That(line.Decided, Is.EqualTo(DecisionKind.RefusedToVisitor));
            Assert.That(line.HashKeyId, Is.EqualTo(AuditHashKey.Process.Id));
            Assert.That(note.Value, Is.Null, "a visitor's value was kept readable");
            Assert.That(note.Hash, Is.Not.Null);
        });
    }

    /// <summary>
    /// A call the policy would ask about every time is a visitor's refusal on the record too, not the policy's own.
    /// </summary>
    [Test]
    public async Task AVisitorsAskEachTime_IsRecordedAsRefusedToAVisitor()
    {
        AgentEngine engine = Engine(new Always(ToolApproval.AskEachTime));

        using (TurnIdentity.Use(new TurnIdentity("guesthouse", IsDemonstration: true) { IsVisitor = true }))
            await engine.ProcessPromptAsync(engine.StartConversation(), "send hello");

        Assert.That(_sink.Decisions.Select(line => line.Decided), Is.EqualTo(new[] { DecisionKind.RefusedToVisitor }));
    }

    /// <summary>
    /// A refusal the record can't take is said to the model as the audit being unavailable, and the tool still
    /// doesn't run.
    /// </summary>
    [Test]
    public async Task ARefusalTheRecordCantTake_TellsTheModelTheAuditIsUnavailable()
    {
        var tools = new SendTools();
        AgentEngine engine = Engine(new Always(ToolApproval.Refuse), tools);
        Conversation conversation = engine.StartConversation();
        _sink.Ready = false;

        await engine.ProcessPromptAsync(conversation, "send hello");

        Assert.Multiple(() =>
        {
            Assert.That(ResultOfTheCall(conversation), Does.Contain("Audit unavailable. Send was not run"));
            Assert.That(tools.Sent, Is.Empty);
            Assert.That(_sink.Decisions, Is.Empty);
        });
    }

    /// <summary>The wrappers a turn may put around a chat's frozen copy of an audited tool, or none.</summary>
    private static IEnumerable<TestCaseData> Wrappers()
    {
        yield return new TestCaseData((Func<AIFunction, AIFunction>)(frozen => frozen)).SetArgDisplayNames("frozen");
        yield return new TestCaseData((Func<AIFunction, AIFunction>)(frozen =>
            new RefusedTool(frozen, DecisionKind.Refused))).SetArgDisplayNames("refused");
        yield return new TestCaseData((Func<AIFunction, AIFunction>)(frozen =>
            new ApprovalRequiredAIFunction(frozen))).SetArgDisplayNames("asked");
        yield return new TestCaseData((Func<AIFunction, AIFunction>)(frozen =>
            new EachTimeTool(new ApprovalRequiredAIFunction(frozen)))).SetArgDisplayNames("asked every time");
    }

    /// <summary>What the model was handed for its one call, in the chat's history.</summary>
    private static string? ResultOfTheCall(Conversation conversation) =>
        conversation.Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().Single()
            .Result?.ToString();

    /// <summary>
    /// The engine with the sending tool under this policy, auditing under the configured key, on a model that sends
    /// hello and then says done.
    /// </summary>
    private AgentEngine Engine(IApprovalPolicy policy, SendTools? tools = null)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("c1", "Send", new Dictionary<string, object?> { ["note"] = "hello" })])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, _options, new EngineLimits())
            .WithToolsets([tools ?? new SendTools()]).WithApprovals(policy).WithAudit(_sink).Build();
    }

    /// <summary>A destructive tool whose note the audit may keep readable, keeping the notes it sent.</summary>
    private sealed class SendTools
    {
        /// <summary>The notes sent, in order.</summary>
        internal List<string> Sent { get; } = [];

        /// <summary>Sends the note.</summary>
        [Description("Sends a note.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Send([Description("The note.")][ReadableInAudit] string note)
        {
            Sent.Add(note);
            return "sent";
        }
    }

    /// <summary>A host's own policy that decides the same for every tool.</summary>
    private sealed class Always(ToolApproval approval) : IApprovalPolicy
    {
        /// <summary>The one answer, whatever the tool.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => approval;
    }
}
