namespace LouisAgent.Api.Budgets.Messages.Holes;

/// <summary>The stored budget, and the wire name in it that no choice has.</summary>
public sealed record UnknownStoredChoiceHoles(string Id, string Wire);
