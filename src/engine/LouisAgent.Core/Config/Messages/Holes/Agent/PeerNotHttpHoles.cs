namespace LouisAgent.Core.Config.Messages.Holes.Agent;

/// <summary>A peer whose address isn't an http or https address: its name, and the address it was given.</summary>
public sealed record PeerNotHttpHoles(string Name, string Address);
