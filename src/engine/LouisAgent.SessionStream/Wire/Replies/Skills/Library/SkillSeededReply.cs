namespace LouisAgent.SessionStream.Wire.Replies.Skills.Library;

/// <summary>What a seed upgrade did to the skills folder.</summary>
/// <param name="Added">The seed's skills the folder lacked, now approved there.</param>
/// <param name="Kept">The seed's skills the folder already had, left as they were.</param>
public sealed record SkillSeededReply(IReadOnlyList<string> Added, IReadOnlyList<string> Kept);
