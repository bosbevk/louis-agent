namespace LouisAgent.Cli.Messages.Holes;

/// <summary>A call waiting on the person: the tool, and what it would be called with, in a few words.</summary>
public sealed record AskToRunHoles(string Name, string Arguments);
