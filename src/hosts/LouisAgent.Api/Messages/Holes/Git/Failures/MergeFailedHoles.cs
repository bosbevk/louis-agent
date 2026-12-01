namespace LouisAgent.Api.Messages.Holes.Git.Failures;

/// <summary>A merge git couldn't make: the branch, and what git said.</summary>
public sealed record MergeFailedHoles(string Branch, string Detail);
