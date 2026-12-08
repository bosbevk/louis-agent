namespace LouisAgent.Orchestrator.Messages.Holes.Answers;

/// <summary>What the model is told of an error it marked as expected: the error's id.</summary>
public sealed record AcknowledgedHoles(string ErrorId);
