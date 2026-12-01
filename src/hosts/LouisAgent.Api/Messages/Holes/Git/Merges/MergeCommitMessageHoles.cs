namespace LouisAgent.Api.Messages.Holes.Git.Merges;

/// <summary>A merge commit's message: the branch merged, and the checked-out branch it is merged into.</summary>
public sealed record MergeCommitMessageHoles(string Branch, string? Current);
