namespace LouisAgent.SessionStream.Wire.Replies.Approvals;

/// <summary>
/// Every request for approval a chat asked, in the order asked, each with where it stands: the engine's truth, which a
/// client's cards show rather than keep their own.
/// </summary>
/// <param name="Approvals">Each request's state.</param>
public sealed record ApprovalStatesReply(IReadOnlyList<ApprovalRequestState> Approvals);
