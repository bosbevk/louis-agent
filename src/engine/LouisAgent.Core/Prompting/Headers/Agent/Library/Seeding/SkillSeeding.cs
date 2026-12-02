namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;

/// <summary>What a seed upgrade did: the skills it added, and the ones it kept as the folder had them.</summary>
/// <param name="Added">The seed's skills the folder lacked, now in it.</param>
/// <param name="Kept">The seed's skills the folder already had, left as they were.</param>
public sealed record SkillSeeding(IReadOnlyList<string> Added, IReadOnlyList<string> Kept);
