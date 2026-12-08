namespace LouisAgent.Orchestrator.Messages.Holes.Answers;

/// <summary>A refusal from louis-agent's API: its status code and the body it sent.</summary>
public sealed record HttpFailedHoles(int Status, string Body);
