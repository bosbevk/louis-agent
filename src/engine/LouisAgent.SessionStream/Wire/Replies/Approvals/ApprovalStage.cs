namespace LouisAgent.SessionStream.Wire.Replies.Approvals;

/// <summary>
/// Where a request for approval stands, as the engine holds it: no answer yet, an answer kept but its set not yet sent
/// on, or settled in the chat's history. Settled is the decision's, not the tool's: whether a call ran well is its
/// result's to say.
/// </summary>
public enum ApprovalStage
{
    /// <summary>No answer yet; the person may still answer it.</summary>
    Waiting,

    /// <summary>An answer kept, while another request of its set still waits; it runs nothing yet.</summary>
    Answered,

    /// <summary>The decision is in the chat's history: its set went on, or a message wrote it over.</summary>
    Done
}
