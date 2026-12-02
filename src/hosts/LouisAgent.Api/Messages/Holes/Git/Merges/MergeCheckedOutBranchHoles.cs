namespace LouisAgent.Api.Messages.Holes.Git.Merges;

/// <summary>A merge asked of the checked-out branch itself: its name.</summary>
public sealed record MergeCheckedOutBranchHoles(string Branch);
