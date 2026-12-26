using LouisAgent.SessionStream.Wire.Requests.Approvals;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// A call the agent wants to make that waits for the person's yes or no: the request's id the answer names, the tool
/// and what it would be called with, and where it stands. Kept with the chat, so a card still asks, or says how it
/// ended, after a reload.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed class PendingApproval(string requestId, string toolName)
{
    /// <summary>The id the answer names.</summary>
    public string RequestId { get; } = requestId;

    /// <summary>The tool the call is to.</summary>
    public string ToolName { get; } = toolName;

    /// <summary>What the tool would be called with, as the card shows it; none when the call gives nothing.</summary>
    public string? Input { get; init; }

    /// <summary>The call is asked about every time, so no yes for the chat is offered.</summary>
    public bool EachTime { get; init; }

    /// <summary>Where the call stands: waiting, answered, or written over by the person's new message.</summary>
    public ApprovalState State { get; set; }

    /// <summary>Shows the person's answer on the request.</summary>
    /// <remarks>A switch on the choice (ADR 0051), one arm a state.</remarks>
    public void TakeAnswer(ApprovalChoice choice) => State = choice switch
    {
        ApprovalChoice.Approved => ApprovalState.Approved,
        ApprovalChoice.ApprovedForThisChat => ApprovalState.ApprovedForThisChat,
        _ => ApprovalState.Rejected
    };
}
