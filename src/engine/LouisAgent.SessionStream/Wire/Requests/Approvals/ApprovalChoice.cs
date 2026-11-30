using LouisAgent.Choices;

namespace LouisAgent.SessionStream.Wire.Requests.Approvals;

/// <summary>
/// The person's answer to a call the agent wants to make: this once, this call and any identical one for the rest of
/// the chat, or no.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum ApprovalChoice
{
    /// <summary>The call runs, this once.</summary>
    [WireName("approved")] Approved,

    /// <summary>
    /// The call runs, and a later call in this chat to the same tool with exactly the same arguments runs unasked.
    /// </summary>
    [WireName("approved_for_this_chat")] ApprovedForThisChat,

    /// <summary>The call doesn't run, and the agent is told the person said no.</summary>
    [WireName("rejected")] Rejected
}
