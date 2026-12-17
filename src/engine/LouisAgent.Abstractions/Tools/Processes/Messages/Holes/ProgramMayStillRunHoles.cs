namespace LouisAgent.Abstractions.Tools.Processes.Messages.Holes;

/// <summary>The program that couldn't be stopped whole, and the process it was started as.</summary>
public sealed record ProgramMayStillRunHoles(string Program, int ProcessId);
