namespace LouisAgent.Packs.DotNet.Messages.Holes;

/// <summary>The project or solution asked for that isn't in the workspace.</summary>
public sealed record DotNetProjectNotFoundHoles(string Project);
