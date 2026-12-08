namespace LouisAgent.Orchestrator.Messages.Holes.Answers;

/// <summary>What the model is told of an error it handed to people: the error and the team it went to.</summary>
public sealed record EscalatedHoles(string ErrorId, string Team);
