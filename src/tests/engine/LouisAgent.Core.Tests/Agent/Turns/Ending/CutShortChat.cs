using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Tests.Agent.Audit;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns.Ending;

/// <summary>
/// A chat whose model streams a test's script and can fail or wait midway, so a test can cut a turn short as a failure,
/// a stop or a leaving client does, then read what the chat kept, one line a message, and what the model is sent next.
/// </summary>
internal sealed class CutShortChat : IDisposable
{
    /// <summary>Ends the turn under way, as the person's stop does.</summary>
    private readonly CancellationTokenSource _stop = new();

    /// <summary>The model, following the script.</summary>
    private readonly ScriptedModel _model;

    /// <summary>The engine the chat runs on.</summary>
    private readonly AgentEngine _engine;

    /// <summary>A chat on this script, its text paced or not, under the host's rule when a test gives one.</summary>
    public CutShortChat(IReadOnlyList<Answer> script, bool paced = false, IApprovalPolicy? approvals = null)
    {
        _model = new ScriptedModel(script);
        var options = TestPaths.Agent();
        options.StreamPace = paced;
        var builder = AgentEngine.CreateBuilder(new CompositeSkillProvider(), _model, options, new EngineLimits())
            .WithToolsets([Tools]).WithAudit(Sink);
        _engine = (approvals is null ? builder : builder.WithApprovals(approvals)).Build();
        Conversation = _engine.StartConversation();
    }

    /// <summary>The tools, keeping what ran.</summary>
    public TillTools Tools { get; } = new();

    /// <summary>The audit record, which a test can make refuse a line.</summary>
    public RecordingAuditSink Sink { get; } = new();

    /// <summary>The chat.</summary>
    public Conversation Conversation { get; }

    /// <summary>The token a test's turn runs on, cancelled by <see cref="Stop"/>.</summary>
    public CancellationToken Stopping => _stop.Token;

    /// <summary>What the chat holds after its system prompt, one line a message.</summary>
    public IReadOnlyList<string> Held => Lines(Conversation.Messages);

    /// <summary>What the model was sent last after the system prompt, one line a message.</summary>
    public IReadOnlyList<string> SentLast => Lines(_model.Requests[^1]);

    /// <summary>A call to one of the tools.</summary>
    public static FunctionCallContent Call(string id, string tool) => new(id, tool);

    /// <summary>The line of a call closed because its turn ended before its result came.</summary>
    public static string Closed(string id) => $"{id} = {MessageText.Format(AgentToolMessage.CallInterrupted)}";

    /// <summary>The person stops the turn.</summary>
    public void Stop() => _stop.Cancel();

    /// <summary>The person writes, and the turn is streamed to its end.</summary>
    public Task SayAsync(string words, CancellationToken cancellationToken = default) =>
        ReadAsync(_engine.StreamPromptAsync(Conversation, words, cancellationToken));

    /// <summary>
    /// The person writes after the turn that was cut short, however far the script got, and the model says it is done.
    /// </summary>
    public Task GoOnAsync(string words)
    {
        _model.IsOver = true;
        return SayAsync(words);
    }

    /// <summary>The person approves the one call the chat's last message asks about.</summary>
    public void Approve()
    {
        var request = Conversation.Messages[^1].Contents.OfType<ToolApprovalRequestContent>().Single();
        _engine.AnswerApproval(Conversation, request.RequestId, ApprovalChoice.Approved);
    }

    /// <summary>The turn the kept answers send, streamed to its end.</summary>
    public Task ResumeAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(_engine.StreamAnswersAsync(Conversation, cancellationToken));

    /// <summary>The person writes, and stops the turn at the first update that matches, still reading it.</summary>
    public async Task StopAtAsync(string words, Func<ChatResponseUpdate, bool> stops)
    {
        await foreach (var update in _engine.StreamPromptAsync(Conversation, words, Stopping))
            if (stops(update))
                Stop();
    }

    /// <summary>The person writes, and their client leaves at the first update that matches.</summary>
    public async Task LeaveAtAsync(string words, Func<ChatResponseUpdate, bool> leaves)
    {
        await foreach (var update in _engine.StreamPromptAsync(Conversation, words))
            if (leaves(update))
                return;
        Assert.Fail("the turn ended before the client left");
    }

    /// <summary>Lets go of the stop.</summary>
    public void Dispose() => _stop.Dispose();

    /// <summary>Reads a turn to its end.</summary>
    private static async Task ReadAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        await foreach (var _ in turn)
        {
        }
    }

    /// <summary>Each message after the system prompt as one line: its role, then what it holds.</summary>
    private static IReadOnlyList<string> Lines(IReadOnlyList<ChatMessage> messages) =>
        [.. messages.Skip(1).Select(message => $"{message.Role}: {string.Join(" | ", message.Contents.Select(Said))}")];

    /// <summary>One thing a message holds, in words.</summary>
    private static string Said(AIContent content) => content switch
    {
        FunctionCallContent call => $"{call.Name} {call.CallId}",
        FunctionResultContent result => $"{result.CallId} = {result.Result}",
        TextReasoningContent thought => $"thought {thought.Text} [{thought.ProtectedData}]",
        ToolApprovalRequestContent request => $"asks {request.ToolCall.CallId}",
        ToolApprovalResponseContent answer => $"{(answer.Approved ? "approves" : "rejects")} {answer.ToolCall.CallId}",
        _ => content.ToString() ?? string.Empty
    };

    /// <summary>One answer of the model: what it streams, one update each, and how it ends.</summary>
    /// <param name="Contents">What it streams.</param>
    internal sealed record Answer(params AIContent[] Contents)
    {
        /// <summary>What happens between its contents and its end: a failure, a wait, or nothing.</summary>
        public Func<CancellationToken, Task> Then { get; init; } = _ => Task.CompletedTask;

        /// <summary>Why it ended.</summary>
        public ChatFinishReason Finish { get; init; } = ChatFinishReason.Stop;

        /// <summary>The model's provider fails once these are streamed.</summary>
        public static Answer Failing(params AIContent[] contents) => new(contents)
        {
            Then = _ => throw new HttpRequestException("the model is down")
        };

        /// <summary>The model streams these, then nothing more until the turn is stopped.</summary>
        public static Answer Hanging(params AIContent[] contents) => new(contents)
        {
            Then = stopped => Task.Delay(Timeout.Infinite, stopped)
        };
    }

    /// <summary>
    /// Tools that take money, one that reads, one that always fails, and one an answer can be made to end with.
    /// </summary>
    internal sealed class TillTools
    {
        /// <summary>How many payments ran.</summary>
        internal int Paid { get; private set; }

        /// <summary>What happens while a slow payment runs.</summary>
        internal Action WhilePaying { get; set; } = () => { };

        /// <summary>Takes a payment.</summary>
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay() => $"paid {++Paid}";

        /// <summary>Takes a payment, then waits for a receipt that never comes.</summary>
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public async Task<string> PaySlowly(CancellationToken cancellationToken = default)
        {
            Paid++;
            WhilePaying();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return "a receipt";
        }

        /// <summary>Looks in the till.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Look() => "empty";

        /// <summary>Always fails.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Jam() => throw new InvalidOperationException("the till is jammed");

        /// <summary>Offers the person their next choices, which ends the turn.</summary>
        [EndsTurn]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Offer() => "Offered.";
    }

    /// <summary>A model that streams the script's answers in order, and keeps each request it was sent.</summary>
    private sealed class ScriptedModel(IReadOnlyList<Answer> script) : IChatClient
    {
        /// <summary>Each request's messages, as they were sent.</summary>
        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        /// <summary>Whether the script is over, so the model only says it is done.</summary>
        public bool IsOver { get; set; }

        /// <summary>Streams the next answer, one update each content, then what it does before it ends.</summary>
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var answer = IsOver ? new Answer(new TextContent("Done.")) : script[Requests.Count];
            Requests.Add([.. messages]);
            string id = $"answer-{Requests.Count}";
            foreach (var content in answer.Contents)
                yield return new ChatResponseUpdate(ChatRole.Assistant, [content]) { MessageId = id };

            await answer.Then(cancellationToken);
            yield return new ChatResponseUpdate
            {
                FinishReason = answer.Finish,
                MessageId = id
            };
        }

        /// <summary>Only streamed turns are cut short here.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        /// <summary>The model offers no services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }
}
