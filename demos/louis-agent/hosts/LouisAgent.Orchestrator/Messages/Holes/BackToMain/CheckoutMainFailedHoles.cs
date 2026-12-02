namespace LouisAgent.Orchestrator.Messages.Holes.BackToMain;

/// <summary>The main branch that couldn't be checked out, and what git said.</summary>
public sealed record CheckoutMainFailedHoles(string Branch, string Output);
