namespace LouisAgent.Core.Prompting.Messages.Holes.Drafting;

/// <summary>The skill that wasn't drafted, and its problems, one to a line.</summary>
public sealed record DraftNotKeptHoles(string Skill, string Problems);
