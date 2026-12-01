namespace LouisAgent.Api.Messages.Holes.Git.Merges;

/// <summary>A merge made: the branch, the checked-out branch it went into, and the commit it made.</summary>
public sealed record MergedHoles(string Branch, string? Current, string Head);
