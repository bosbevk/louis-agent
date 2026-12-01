namespace LouisAgent.Api.Messages.Holes.Git.Merges;

/// <summary>A branch already merged: its name, and the checked-out branch it is merged into.</summary>
public sealed record MergeAlreadyMergedHoles(string Branch, string? Current);
