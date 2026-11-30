using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// The history a turn hands the tool loop: the chat's own messages, except that each one holding a request for
/// approval or an answer goes as the turn's own copy, so the loop can mark the calls it settles without changing a
/// message already sent.
/// </summary>
/// <remarks>
/// Microsoft's tool loop finds an answered call through the request in the history it is given, and marks that
/// request's call as only a record once it has run or been rejected. Our history is append-only, so what the loop may
/// mark is a copy the turn owns; a later turn still knows the call is settled, since the history holds its result.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0008-history-is-append-only.md">ADR 0008: history is append-only</seealso>
internal static class ToolLoopHistory
{
    /// <summary>The chat's messages as the tool loop gets them; the same list when none holds an approval.</summary>
    public static IReadOnlyList<ChatMessage> From(IReadOnlyList<ChatMessage> history) =>
        history.Any(HoldsApprovals)
            ? [.. history.Select(message => HoldsApprovals(message) ? Owned(message) : message)]
            : history;

    /// <summary>The message holds a request for approval or an answer to one.</summary>
    private static bool HoldsApprovals(ChatMessage message) =>
        message.Contents.Any(content => content is ToolApprovalRequestContent or ToolApprovalResponseContent);

    /// <summary>The message's copy, each request and answer in it on a copy of its call.</summary>
    private static ChatMessage Owned(ChatMessage message)
    {
        var owned = message.Clone();
        owned.Contents = [.. message.Contents.Select(Owned)];
        return owned;
    }

    /// <summary>A request's or an answer's copy on a copy of its call; anything else as it is.</summary>
    private static AIContent Owned(AIContent content) => content switch
    {
        ToolApprovalRequestContent { ToolCall: FunctionCallContent call } request =>
            new ToolApprovalRequestContent(request.RequestId, FunctionCallCopy.Of(call)),
        ToolApprovalResponseContent { ToolCall: FunctionCallContent call } response =>
            new ToolApprovalResponseContent(response.RequestId, response.Approved, FunctionCallCopy.Of(call))
            {
                Reason = response.Reason
            },
        _ => content
    };
}
