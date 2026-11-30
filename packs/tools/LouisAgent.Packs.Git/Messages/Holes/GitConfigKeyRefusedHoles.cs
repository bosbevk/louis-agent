namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>The config key SetConfig won't set, and the keys it will.</summary>
public sealed record GitConfigKeyRefusedHoles(string Key, string Allowed);
