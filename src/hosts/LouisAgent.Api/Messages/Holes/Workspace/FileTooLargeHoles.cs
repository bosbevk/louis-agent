namespace LouisAgent.Api.Messages.Holes.Workspace;

/// <summary>A workspace file over the host's size: its name, and that size as the host set it.</summary>
public sealed record FileTooLargeHoles(string Name, string Max);
