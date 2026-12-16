using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Turns.Ending;

/// <summary>
/// One streamed reply on its way into the chat: added whole when the model finishes it. Closed before that, it keeps
/// what it did up to its last tool call, so the next turn's model knows what was done, and nothing half written.
/// </summary>
/// <remarks>
/// Scope guard: completed or not, the reply is closed as the turn leaves it, the way a database transaction never
/// committed is rolled back. A failure, a stop and a client that leaves all close a streamed turn this one way, so no
/// ending of a turn can be forgotten, and a client that leaves raises nothing a catch could see.
/// </remarks>
/// <param name="conversation">The chat the reply joins.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0008-history-is-append-only.md">ADR 0008: history is append-only</seealso>
internal sealed class StreamedReply(Conversation conversation) : IDisposable
{
    /// <summary>What the reply has streamed so far, in order.</summary>
    private readonly List<ChatResponseUpdate> _updates = [];

    /// <summary>The chat has the whole reply, so closing it adds nothing more.</summary>
    private bool _completed;

    /// <summary>What the reply has streamed so far, in order.</summary>
    public IReadOnlyList<ChatResponseUpdate> Updates => _updates;

    /// <summary>
    /// The model stopped at the output limit; a tool call it was writing then never reaches the stream, so without
    /// another request the turn would just stop.
    /// </summary>
    public bool IsCutOff =>
        _updates.LastOrDefault(update => update.FinishReason is not null)?.FinishReason == ChatFinishReason.Length;

    /// <summary>Takes the next update of the reply.</summary>
    public void Add(ChatResponseUpdate update) => _updates.Add(update);

    /// <summary>Adds the finished reply to the chat, whole and once.</summary>
    public void Complete()
    {
        if (_completed) return;
        _completed = true;
        conversation.AddMessages(_updates);
    }

    /// <summary>
    /// Closes the reply: one never completed adds its finished rounds and its last calls, each call with its result or
    /// one that says it may have run.
    /// </summary>
    public void Dispose()
    {
        if (_completed) return;
        _completed = true;

        // Everything after the last call or result is the model's unfinished writing: an answer cut off, or half a
        // thought, which has no signature yet.
        int lastOfTheCalls = _updates.FindLastIndex(HoldsACallOrAResult);
        if (lastOfTheCalls < 0) return;

        var kept = _updates.Take(lastOfTheCalls + 1).ToChatResponse().Messages;
        // A request for approval the person may never have seen isn't left waiting for their answer.
        foreach (var message in kept)
            message.Contents = [.. message.Contents.Where(content => content is not ToolApprovalRequestContent)];
        conversation.AddRange(kept.Where(message => message.Contents.Count > 0));
        conversation.AddRange(ClosingOf([.. kept.SelectMany(message => message.Contents)]));
    }

    /// <summary>The update holds a tool call or what one answered.</summary>
    private static bool HoldsACallOrAResult(ChatResponseUpdate update) =>
        update.Contents.Any(content => content is FunctionCallContent or FunctionResultContent);

    /// <summary>
    /// The one message that closes each call still waiting for a result; none when every call has one. A result answers
    /// the earliest open call with its id, so a client that reuses an id across rounds is still matched call by call.
    /// </summary>
    private static IReadOnlyList<ChatMessage> ClosingOf(IReadOnlyList<AIContent> contents)
    {
        List<FunctionCallContent> open = [];
        foreach (var content in contents)
        {
            if (content is FunctionCallContent call) open.Add(call);
            if (content is not FunctionResultContent result) continue;

            int answered = open.FindIndex(waiting =>
                string.Equals(waiting.CallId, result.CallId, StringComparison.Ordinal));
            if (answered >= 0) open.RemoveAt(answered);
        }

        string interrupted = MessageText.Format(AgentToolMessage.CallInterrupted);
        var closed = open.Select(call => new FunctionResultContent(call.CallId, interrupted)).ToList<AIContent>();
        return closed.Count == 0 ? [] : [new ChatMessage(ChatRole.Tool, closed)];
    }
}
