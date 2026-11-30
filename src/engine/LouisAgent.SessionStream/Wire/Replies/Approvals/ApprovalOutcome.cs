namespace LouisAgent.SessionStream.Wire.Replies.Approvals;

/// <summary>What a request for approval came to: the person's answer, or the message they wrote instead.</summary>
public enum ApprovalOutcome
{
    /// <summary>The call may run, this once.</summary>
    Approved,

    /// <summary>The call may run, and the same call with the same arguments for the rest of the chat.</summary>
    ApprovedForThisChat,

    /// <summary>The person said no.</summary>
    Rejected,

    /// <summary>The person wrote before every request of its set had an answer, so the set was rejected.</summary>
    WrittenOver
}
