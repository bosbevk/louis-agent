namespace LouisAgent.Abstractions.Messages.Holes.Processes;

/// <summary>The program that couldn't be stopped whole, and the end of what it printed.</summary>
public sealed record ProgramNotStoppedHoles(string Program, string Output);
