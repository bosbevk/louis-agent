namespace LouisAgent.Abstractions.Messages.Holes.Processes;

/// <summary>How long the program ran before it was killed.</summary>
public sealed record ProgramKilledHoles(int Seconds);
