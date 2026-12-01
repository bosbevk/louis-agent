namespace LouisAgent.Core.Delegation.Messages.Holes.Asks;

/// <summary>The peers to choose among, when there are more than one and none was named.</summary>
public sealed record PeerNameNeededHoles(string Peers);
