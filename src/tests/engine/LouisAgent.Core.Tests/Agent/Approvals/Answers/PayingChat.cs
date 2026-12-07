using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Answers;

/// <summary>
/// A chat on an engine that asks before anything destructive, whose model pays each amount it is given in one answer,
/// as calls <c>c1</c>, <c>c2</c> and on, then says it is done. A test asks, answers by call and resumes through the
/// engine as a host would, and reads what was paid.
/// </summary>
internal sealed class PayingChat
{
    /// <summary>The tool the model calls, keeping what it paid.</summary>
    private readonly PayTools _tools = new();

    /// <summary>
    /// A chat whose model pays these amounts in its first answer, and says it is done to the next three.
    /// </summary>
    public PayingChat(params int[] amounts)
    {
        Model = new FakeChatClient(_ => PayEach(amounts), _ => Done(), _ => Done(), _ => Done());
        Engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), Model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([_tools]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();
        Conversation = Engine.StartConversation();
    }

    /// <summary>The model, with every request it was sent.</summary>
    public FakeChatClient Model { get; }

    /// <summary>The engine the chat runs on.</summary>
    public AgentEngine Engine { get; }

    /// <summary>The chat; a test that stores and reads it back puts the restored one here.</summary>
    public Conversation Conversation { get; set; }

    /// <summary>The amounts the tool paid, in order.</summary>
    public IReadOnlyList<int> Paid => _tools.Paid;

    /// <summary>The person asks the model to pay; the turn ends with a request for each call.</summary>
    public Task<List<ChatResponseUpdate>> AskAsync() => SayAsync("pay");

    /// <summary>The person answers the request for this call, through the engine, by the request's id.</summary>
    public ApprovalAnswerReceipt Answer(string callId, bool approved) =>
        Engine.AnswerApproval(Conversation, RequestFor(callId),
            approved ? ApprovalChoice.Approved : ApprovalChoice.Rejected);

    /// <summary>The turn the recorded answers send, streamed whole.</summary>
    public async Task<List<ChatResponseUpdate>> ResumeAsync()
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in Engine.StreamAnswersAsync(Conversation))
            updates.Add(update);
        return updates;
    }

    /// <summary>The person writes again, and the turn is streamed whole.</summary>
    public async Task<List<ChatResponseUpdate>> SayAsync(string words,
        CancellationToken cancellationToken = default)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in Engine.StreamPromptAsync(Conversation, words, cancellationToken))
            updates.Add(update);
        return updates;
    }

    /// <summary>What the model was told for this call, in the last request it was sent.</summary>
    public string? ResultSentFor(string callId) => Model.Requests[^1].Messages
        .SelectMany(message => message.Contents)
        .OfType<FunctionResultContent>()
        .SingleOrDefault(result => result.CallId == callId)?.Result?.ToString();

    /// <summary>The model says it is done.</summary>
    private static ChatResponse Done() => new(new ChatMessage(ChatRole.Assistant, "done"));

    /// <summary>The id of the request the chat's history holds for this call.</summary>
    public string RequestFor(string callId) => Conversation.Messages
        .SelectMany(message => message.Contents)
        .OfType<ToolApprovalRequestContent>()
        .First(request => request.ToolCall is FunctionCallContent call && call.CallId == callId).RequestId;

    /// <summary>One answer that pays each amount, the calls numbered from c1.</summary>
    private static ChatResponse PayEach(int[] amounts)
    {
        List<AIContent> calls = [];
        for (int i = 0; i < amounts.Length; i++)
            calls.Add(new FunctionCallContent($"c{i + 1}", nameof(PayTools.Pay),
                new Dictionary<string, object?> { ["amount"] = amounts[i] }));
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, calls));
    }
}
