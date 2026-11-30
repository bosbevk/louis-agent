namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>What git said when its configuration couldn't be read before a read.</summary>
public sealed record GitConfigUnreadableHoles(string Output);
