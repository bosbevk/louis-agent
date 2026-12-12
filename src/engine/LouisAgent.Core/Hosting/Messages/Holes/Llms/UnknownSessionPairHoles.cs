namespace LouisAgent.Core.Hosting.Messages.Holes.Llms;

/// <summary>A pair this host doesn't offer, and the ones it does with its default marked, or <c>none</c>.</summary>
public sealed record UnknownSessionPairHoles(string Pair, string Available);
