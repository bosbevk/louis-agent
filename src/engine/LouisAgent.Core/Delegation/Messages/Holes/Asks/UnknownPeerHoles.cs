namespace LouisAgent.Core.Delegation.Messages.Holes.Asks;

/// <summary>The peer named that this instance doesn't have, and the peers it does.</summary>
public sealed record UnknownPeerHoles(string Agent, string Peers);
