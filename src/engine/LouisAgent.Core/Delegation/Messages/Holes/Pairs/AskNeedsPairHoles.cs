namespace LouisAgent.Core.Delegation.Messages.Holes.Pairs;

/// <summary>
/// The agent's address asked without a pair when its file names none, and the pairs this host offers, the default
/// marked.
/// </summary>
public sealed record AskNeedsPairHoles(string Address, string Pairs);
