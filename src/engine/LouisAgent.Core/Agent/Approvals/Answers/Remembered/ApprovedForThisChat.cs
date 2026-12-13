using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers.Remembered;

/// <summary>
/// The calls a person approved for the rest of a chat, each its tool and its exact arguments, remembered as the answer
/// joins the chat's history, a saved history brought back too. It holds no lock of its own: the chat's answers hold
/// theirs around it.
/// </summary>
internal sealed class ApprovedForThisChat
{
    /// <summary>The calls approved for the rest of this chat.</summary>
    private readonly HashSet<CallKey> _calls = [];

    /// <summary>The request is for a call the person approved for the rest of this chat.</summary>
    public bool Remembers(ToolApprovalRequestContent request) =>
        request.ToolCall is FunctionCallContent call && _calls.Contains(CallKey.Of(call));

    /// <summary>
    /// Remembers the calls the answers among these messages approved for this chat; a set left half answered left no
    /// answer in the history, so it remembers nothing.
    /// </summary>
    public void RememberFrom(IReadOnlyList<ChatMessage> history)
    {
        var marked = history.SelectMany(message => message.Contents).OfType<ToolApprovalResponseContent>()
            .Where(answer => answer.Approved && ApprovalAnswers.IsMarked(answer, ApprovalAnswers.ForThisChatMark))
            .Select(answer => answer.ToolCall).OfType<FunctionCallContent>();
        foreach (var call in marked) _calls.Add(CallKey.Of(call));
    }
}
