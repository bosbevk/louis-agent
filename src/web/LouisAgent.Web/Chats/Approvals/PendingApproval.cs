using LouisAgent.SessionStream.Wire.Requests.Approvals;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// A call the agent wants to make that waits for the person's yes or no: the request's id the answer names, the tool
/// and what it would be called with, and the answer once given. Kept with the chat, so a card still asks after a
/// reload.
/// </summary>
public sealed class PendingApproval
{
    /// <summary>The id the answer names.</summary>
    public required string RequestId { get; init; }

    /// <summary>The tool the call is to.</summary>
    public required string ToolName { get; init; }

    /// <summary>What the tool would be called with, as the card shows it; none when the call gives nothing.</summary>
    public string? Input { get; init; }

    /// <summary>The person's answer: this once, for this chat, no, or none while it waits.</summary>
    public ApprovalChoice? Answer { get; set; }
}
