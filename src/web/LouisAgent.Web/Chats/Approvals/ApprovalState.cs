namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// Where a call the agent asked about stands, as its card shows it: waiting for the person, answered one of three ways,
/// or written over, when the person sent a new message before every request of its set had an answer and the engine
/// rejected the whole set.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum ApprovalState
{
    /// <summary>No answer yet; the card asks.</summary>
    Waiting,

    /// <summary>The person let the call run, this once.</summary>
    Approved,

    /// <summary>The person let the call run, and the same call for the rest of the chat.</summary>
    ApprovedForThisChat,

    /// <summary>The person kept the call from running.</summary>
    Rejected,

    /// <summary>The person wrote instead of answering every request of the set, so none of it ran.</summary>
    WrittenOver
}
