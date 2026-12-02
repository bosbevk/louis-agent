namespace LouisAgent.Api.Messages.Holes.Git.Branches;

/// <summary>A branch not yet merged, so not deleted: its name.</summary>
public sealed record BranchNotMergedHoles(string Branch);
