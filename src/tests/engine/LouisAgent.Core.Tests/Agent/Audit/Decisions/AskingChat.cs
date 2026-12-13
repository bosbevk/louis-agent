using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Audit.Decisions;

/// <summary>
/// A chat on an engine whose policy asks before a send, lets a peek run and refuses a wipe, auditing under a
/// configured key, its model following a test's script. A test streams a turn or reads it whole, answers by call, and
/// reads the record, and whether each request was on it before the person was shown it.
/// </summary>
internal sealed class AskingChat
{
    /// <summary>A configured key of 48 bytes, so the line's key can be told from the process's.</summary>
    private static readonly string Key =
        Convert.ToBase64String(Enumerable.Range(0, 48).Select(at => (byte)at).ToArray());

    /// <summary>A chat whose model answers each request with the next of these.</summary>
    public AskingChat(params Func<IList<ChatMessage>, ChatResponse>[] script)
    {
        AgentOptions options = TestPaths.Agent();
        options.AuditHashKey = Key;
        HashKey = AuditHashKey.Of(options);
        Model = new FakeChatClient(script);
        Engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), Model, options, new EngineLimits())
            .WithToolsets([Tools]).WithApprovals(Policy).WithAudit(Sink).Build();
        Conversation = Engine.StartConversation();
    }

    /// <summary>The record, every line kept.</summary>
    public RecordingAuditSink Sink { get; } = new();

    /// <summary>The tools, keeping what ran.</summary>
    public DeskTools Tools { get; } = new();

    /// <summary>The host's policy, which a test can make fail.</summary>
    public DeskPolicy Policy { get; } = new();

    /// <summary>The key the record hashes values under, the configured one.</summary>
    public AuditHashKey HashKey { get; }

    /// <summary>The model, with every request it was sent.</summary>
    public FakeChatClient Model { get; }

    /// <summary>The engine the chat runs on.</summary>
    public AgentEngine Engine { get; }

    /// <summary>The chat.</summary>
    public Conversation Conversation { get; }

    /// <summary>The requests the person was shown before their asked line was on the record, by request id.</summary>
    public List<string> ShownUnrecorded { get; } = [];

    /// <summary>The model makes these calls in one answer.</summary>
    public static Func<IList<ChatMessage>, ChatResponse> Calls(params FunctionCallContent[] calls) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, [.. calls]));

    /// <summary>The model says it is done.</summary>
    public static Func<IList<ChatMessage>, ChatResponse> Done() => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"));

    /// <summary>A call to a send of this note.</summary>
    public static FunctionCallContent Send(string callId, string note = "hello") =>
        new(callId, nameof(DeskTools.Send), new Dictionary<string, object?> { ["note"] = note });

    /// <summary>A call to this tool, with no arguments.</summary>
    public static FunctionCallContent Bare(string callId, string tool) => new(callId, tool);

    /// <summary>
    /// The person writes, and the turn is streamed whole, each request shown checked against the record as it is.
    /// </summary>
    public async Task<List<ChatResponseUpdate>> StreamAsync(string words)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in Engine.StreamPromptAsync(Conversation, words))
            updates.Add(Seen(update));
        return updates;
    }

    /// <summary>The person writes, and the turn's reply is read whole.</summary>
    public Task<string> ProcessAsync(string words) => Engine.ProcessPromptAsync(Conversation, words);

    /// <summary>The person writes, and the turn is streamed or read whole.</summary>
    public Task SayAsync(string words, bool streamed) => streamed ? StreamAsync(words) : ProcessAsync(words);

    /// <summary>The person answers the request for this call, through the engine.</summary>
    public void Answer(string callId, ApprovalChoice choice) =>
        Engine.AnswerApproval(Conversation, RequestFor(callId), choice);

    /// <summary>The turn the kept answers send, streamed whole.</summary>
    public async Task<List<ChatResponseUpdate>> ResumeAsync()
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in Engine.StreamAnswersAsync(Conversation))
            updates.Add(Seen(update));
        return updates;
    }

    /// <summary>
    /// The kept answers go on: streamed as their own turn, or read whole before the person's next words.
    /// </summary>
    public Task GoOnAsync(bool streamed) => streamed ? ResumeAsync() : ProcessAsync("go on");

    /// <summary>The asked line for this call; none when it wasn't written.</summary>
    public AuditEvent.Decision? AskedFor(string callId) =>
        Sink.Decisions.SingleOrDefault(line => line.Decided == DecisionKind.Asked && line.Call == callId);

    /// <summary>
    /// The line of the person's answer to this call, or of their words over it; none when none was written.
    /// </summary>
    public AuditEvent.Decision? AnswerFor(string callId) =>
        Sink.Decisions.SingleOrDefault(line => line.Call == callId && line.Decided is DecisionKind.Approved
            or DecisionKind.ApprovedForThisChat or DecisionKind.Rejected or DecisionKind.WrittenOver);

    /// <summary>The id of the request the chat's history holds for this call.</summary>
    public string RequestFor(string callId) => RequestsIn(Conversation.Messages.SelectMany(message => message.Contents))
        .First(request => request.ToolCall.CallId == callId).RequestId;

    /// <summary>Whether the chat's history holds any request for approval.</summary>
    public bool HoldsARequest => RequestsIn(Conversation.Messages.SelectMany(message => message.Contents)).Count > 0;

    /// <summary>What the model was told for this call, in the last request it was sent.</summary>
    public string? ResultSentFor(string callId) => Model.Requests[^1].Messages
        .SelectMany(message => message.Contents)
        .OfType<FunctionResultContent>()
        .SingleOrDefault(result => result.CallId == callId)?.Result?.ToString();

    /// <summary>The requests for approval among these contents.</summary>
    public static List<ToolApprovalRequestContent> RequestsIn(IEnumerable<AIContent> contents) =>
        contents.OfType<ToolApprovalRequestContent>().ToList();

    /// <summary>The requests for approval the person was shown.</summary>
    public static List<ToolApprovalRequestContent> RequestsIn(IEnumerable<ChatResponseUpdate> updates) =>
        RequestsIn(updates.SelectMany(update => update.Contents));

    /// <summary>Notes each request in an update the person is shown whose asked line isn't on the record yet.</summary>
    private ChatResponseUpdate Seen(ChatResponseUpdate update)
    {
        var recorded = Sink.Decisions.Where(line => line.Decided == DecisionKind.Asked)
            .Select(line => line.Request).ToHashSet();
        ShownUnrecorded.AddRange(RequestsIn(update.Contents).Select(request => request.RequestId)
            .Where(request => !recorded.Contains(request)));
        return update;
    }

    /// <summary>A send that may keep its note readable, a peek that only reads, and a wipe.</summary>
    internal sealed class DeskTools
    {
        /// <summary>The notes sent, in order.</summary>
        internal List<string> Sent { get; } = [];

        /// <summary>How many wipes ran.</summary>
        internal int Wiped { get; private set; }

        /// <summary>Sends the note.</summary>
        [Description("Sends a note.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Send([Description("The note.")][ReadableInAudit] string note)
        {
            Sent.Add(note);
            return "sent";
        }

        /// <summary>Looks, and changes nothing.</summary>
        [Description("Looks at the desk.")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Peek() => "clear";

        /// <summary>Wipes the desk.</summary>
        [Description("Wipes the desk.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = false)]
        public string Wipe()
        {
            Wiped++;
            return "wiped";
        }
    }

    /// <summary>
    /// A host's own policy: a send is asked about, a wipe refused, and anything else runs; told to, it fails instead,
    /// as a policy that reads a store that is down does.
    /// </summary>
    internal sealed class DeskPolicy : IApprovalPolicy
    {
        /// <summary>Whether it fails rather than answer.</summary>
        internal bool Fails { get; set; }

        /// <summary>The answer for the tool, by its name.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity)
        {
            if (Fails) throw new InvalidOperationException("the policy is down");
            return tool switch
            {
                nameof(DeskTools.Send) => ToolApproval.Ask,
                nameof(DeskTools.Wipe) => ToolApproval.Refuse,
                _ => ToolApproval.Run,
            };
        }
    }
}
