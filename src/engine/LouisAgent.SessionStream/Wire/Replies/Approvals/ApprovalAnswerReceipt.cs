namespace LouisAgent.SessionStream.Wire.Replies.Approvals;

/// <summary>
/// What the engine says back to an answer, and the API to the client that sent it: whether it was kept, and how many
/// requests still wait for theirs. The turn goes on only when none waits.
/// </summary>
/// <param name="Status">Whether the answer was kept, or why it was refused.</param>
/// <param name="Outstanding">The chat's requests that still wait for an answer.</param>
public sealed record ApprovalAnswerReceipt(ApprovalAnswerStatus Status, int Outstanding);
