namespace LouisAgent.Api.Messages.Holes.Git.Merges;

/// <summary>A merge refused over uncommitted work: the checked-out branch that has it.</summary>
public sealed record MergeUncommittedChangesHoles(string? Current);
