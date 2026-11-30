namespace LouisAgent.SessionStream.Wire.Replies.Approvals;

/// <summary>One request for approval the chat asked, where it stands, and what it came to, if anything.</summary>
/// <param name="RequestId">The id the request's answer names.</param>
/// <param name="Stage">Where it stands.</param>
/// <param name="Outcome">What it came to; none while it waits.</param>
public sealed record ApprovalRequestState(string RequestId, ApprovalStage Stage, ApprovalOutcome? Outcome);
