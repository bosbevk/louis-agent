namespace LouisAgent.Core.Hosting.Messages.Holes.Llms;

/// <summary>The agent a lookup agent's list is for, and the profile it names on a host that names none of its own.</summary>
public sealed record LookupLlmNeedsProfileHoles(string Role, string Name);
