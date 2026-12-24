using LouisAgent.Choices;

namespace LouisAgent.SessionStream.Wire.Replies.Approvals;

/// <summary>
/// What became of a person's answer to a request for approval: kept until every request has its answer, or refused,
/// and why. A refused answer changes nothing.
/// </summary>
public enum ApprovalAnswerStatus
{
    /// <summary>Kept for the turn that goes on once no request waits; nothing has run.</summary>
    Recorded,

    /// <summary>The chat never asked for this id.</summary>
    UnknownRequest,

    /// <summary>The request has its answer already, kept or sent, and the first one stands.</summary>
    AlreadyAnswered,

    /// <summary>The history can't say which call the id is for, so nothing is trusted.</summary>
    UnreadableHistory,

    /// <summary>
    /// The request's call is asked about every time, so it takes a yes for this once, or a no; the request still waits.
    /// </summary>
    [WireName("not_offered")] NotOffered
}
