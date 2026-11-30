namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>Git's short status of the files that changed.</summary>
public sealed record UncommittedChangesHoles(string Status);
