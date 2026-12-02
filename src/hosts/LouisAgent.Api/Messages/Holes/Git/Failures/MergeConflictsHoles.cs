namespace LouisAgent.Api.Messages.Holes.Git.Failures;

/// <summary>A merge that conflicted and was aborted: the branch, and the files it conflicted in.</summary>
public sealed record MergeConflictsHoles(string Branch, string Files);
