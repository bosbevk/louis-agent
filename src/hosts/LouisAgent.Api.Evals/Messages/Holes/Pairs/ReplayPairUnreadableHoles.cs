namespace LouisAgent.Api.Evals.Messages.Holes.Pairs;

/// <summary>The run, the two words it recorded and the effort words a pair may name.</summary>
public sealed record ReplayPairUnreadableHoles(string Run, string Words, string Efforts);
