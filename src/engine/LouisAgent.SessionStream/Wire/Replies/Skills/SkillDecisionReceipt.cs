namespace LouisAgent.SessionStream.Wire.Replies.Skills;

/// <summary>
/// What the engine says back to a decision about a skill the agent made, and the API to the client that sent it:
/// whether it was taken, and the words the person is shown.
/// </summary>
/// <param name="Status">Whether the decision was taken, or why it was refused.</param>
/// <param name="Reply">What the person is told, as a typed command's reply is.</param>
public sealed record SkillDecisionReceipt(SkillDecisionStatus Status, string Reply);
