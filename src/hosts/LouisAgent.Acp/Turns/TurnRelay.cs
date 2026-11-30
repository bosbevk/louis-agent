using LouisAgent.Acp.Protocol;
using LouisAgent.Acp.Protocol.Updates;
using LouisAgent.Acp.Protocol.Updates.ToolCalls;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Turns;

/// <summary>
/// Tells Rider about a turn while it happens: the model's thinking, its answer as it is written, and each tool call as
/// a card that turns done or failed when its result comes back. A turn that ends waiting on calls the host's policy
/// asks about puts each to Rider, and once every one has its answer, relays the turn they send the same way.
/// </summary>
internal sealed class TurnRelay(AgentEngine agent, JsonRpcWriter writer, PermissionAsk permissions)
{
    /// <summary>Runs the prompt on the session's chat and sends Rider an update for each thing that happens.</summary>
    public async Task StreamAsync(string sessionId, AcpSession session, string prompt,
        CancellationToken turnCancellationToken, CancellationToken serverCancellationToken)
    {
        var turn = agent.StreamPromptAsync(session.Conversation, prompt, turnCancellationToken);
        while (true)
        {
            var asked = await RelayAsync(sessionId, turn, serverCancellationToken);
            if (asked.Count == 0) return;

            await AnswerEachAsync(sessionId, session, asked, turnCancellationToken);

            // Once every request has its answer, the turn they send is relayed the same way.
            turnCancellationToken.ThrowIfCancellationRequested();
            if (!session.Conversation.ApprovalsAnswered) return;
            turn = agent.StreamAnswersAsync(session.Conversation, turnCancellationToken);
        }
    }

    /// <summary>
    /// Puts each call the turn ended waiting on to Rider, and keeps the answer, which runs nothing yet.
    /// </summary>
    private async Task AnswerEachAsync(string sessionId, AcpSession session, List<ToolApprovalRequestContent> asked,
        CancellationToken turnCancellationToken)
    {
        foreach (var request in asked)
        {
            var choice = await permissions.AskAsync(sessionId, request, turnCancellationToken);
            agent.AnswerApproval(session.Conversation, request.RequestId, choice);
        }
    }

    /// <summary>
    /// Relays one turn's updates to Rider as they come, and gives back the requests for approval it ended with.
    /// </summary>
    private async Task<List<ToolApprovalRequestContent>> RelayAsync(string sessionId,
        IAsyncEnumerable<ChatResponseUpdate> turn, CancellationToken serverCancellationToken)
    {
        var asked = new List<ToolApprovalRequestContent>();
        // A new message id after each tool call, so text before and after a tool shows as separate messages.
        string messageId = $"msg_{Guid.NewGuid():N}";
        // Every piece of every update, in the order they came, as one stream.
        await foreach (var content in turn.SelectMany(update => update.Contents))
        {
            switch (content)
            {
                case ToolApprovalRequestContent request:
                    asked.Add(request);
                    break;
                case TextReasoningContent { Text.Length: > 0 } thinking:
                    var thought = new AgentThoughtChunk(new TextBlock(thinking.Text));
                    await SendAsync(sessionId, thought, serverCancellationToken);
                    break;
                case TextContent { Text.Length: > 0 } text:
                    await MessageChunkAsync(sessionId, messageId, text.Text, serverCancellationToken);
                    break;
                case FunctionCallContent call:
                    messageId = $"msg_{Guid.NewGuid():N}";
                    await SendAsync(sessionId, Started(call), serverCancellationToken);
                    break;
                case FunctionResultContent result:
                    await SendAsync(sessionId, Finished(result), serverCancellationToken);
                    break;
            }
        }

        return asked;
    }

    /// <summary>One piece of the agent's message, under <paramref name="messageId"/>.</summary>
    public Task MessageChunkAsync(string sessionId, string messageId, string text,
        CancellationToken cancellationToken)
    {
        var chunk = new AgentMessageChunk(messageId, new TextBlock(text));
        return SendAsync(sessionId, chunk, cancellationToken);
    }

    /// <summary>The card a tool call opens: the tool and what it was asked, and its kind for the icon.</summary>
    private static ToolCall Started(FunctionCallContent call)
    {
        string title = $"{call.Name} {ToolCallText.Describe(call.Arguments)}".Trim();
        return new ToolCall(call.CallId, title, ToolCards.Kind(call.Name), ToolCallStatus.InProgress, call.Arguments);
    }

    /// <summary>
    /// The card's end: failed when the tool threw or its answer starts with "Error", done otherwise, with a preview of
    /// what came back.
    /// </summary>
    private static ToolCallUpdate Finished(FunctionResultContent result)
    {
        string output = result.Result?.ToString() ?? result.Exception?.Message ?? string.Empty;
        bool failed = result.Exception is not null ||
                      output.StartsWith("Error", StringComparison.OrdinalIgnoreCase);
        var status = failed ? ToolCallStatus.Failed : ToolCallStatus.Completed;
        ToolCardContent preview = new(new TextBlock(ToolCards.Preview(output)));
        return new ToolCallUpdate(result.CallId, status, [preview]);
    }

    /// <summary>Sends one update for the session.</summary>
    private Task SendAsync(string sessionId, SessionUpdate update, CancellationToken cancellationToken)
    {
        var notification = new SessionUpdateNotification(sessionId, update);
        return writer.WriteNotificationAsync(SessionUpdateNotification.Method, notification, cancellationToken);
    }
}
