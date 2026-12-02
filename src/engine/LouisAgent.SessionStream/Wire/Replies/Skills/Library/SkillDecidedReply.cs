namespace LouisAgent.SessionStream.Wire.Replies.Skills.Library;

/// <summary>A decision the skills' owner took about a draft, with the hash of the version it holds for.</summary>
/// <param name="Status">Decided, or why not.</param>
/// <param name="Hash">The version kept for a chat; none for an approval or a rejection.</param>
public sealed record SkillDecidedReply(SkillDecisionStatus Status, string? Hash);
