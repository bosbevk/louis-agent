namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Servers;

/// <summary>The key of the guide that isn't there, its name, and the file it would be.</summary>
public sealed record SkillNotFoundHoles(string Key, string Skill, string File);
