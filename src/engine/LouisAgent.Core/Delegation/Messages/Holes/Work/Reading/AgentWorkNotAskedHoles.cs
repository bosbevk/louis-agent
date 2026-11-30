namespace LouisAgent.Core.Delegation.Messages.Holes.Work.Reading;

/// <summary>The address no agent was asked at in this chat, and the ones that were.</summary>
public sealed record AgentWorkNotAskedHoles(string Address, string Asked);
