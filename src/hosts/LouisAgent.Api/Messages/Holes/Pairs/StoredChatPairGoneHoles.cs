namespace LouisAgent.Api.Messages.Holes.Pairs;

/// <summary>A stored chat this host can't bring back, and the pair it was stored on.</summary>
public sealed record StoredChatPairGoneHoles(string Session, string Pair);
