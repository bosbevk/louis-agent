namespace LouisAgent.Api.Budgets.Messages.Holes;

/// <summary>The stored ask, and the wire name in it that no answer has.</summary>
public sealed record UnknownStoredAnswerHoles(string Id, string Wire);
