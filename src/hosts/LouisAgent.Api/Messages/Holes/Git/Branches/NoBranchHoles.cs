namespace LouisAgent.Api.Messages.Holes.Git.Branches;

/// <summary>A branch that doesn't exist: the name it was asked for by.</summary>
public sealed record NoBranchHoles(string? Name);
