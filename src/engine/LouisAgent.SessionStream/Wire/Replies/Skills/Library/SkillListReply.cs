namespace LouisAgent.SessionStream.Wire.Replies.Skills.Library;

/// <summary>The skills of one kind, approved or drafts, by name, each whole.</summary>
/// <param name="Skills">Each skill's files.</param>
public sealed record SkillListReply(IReadOnlyList<SkillFilesReply> Skills);
