namespace LouisAgent.Cli.Messages.Holes;

/// <summary>How a tool call ended, and the first line of what came of it.</summary>
internal sealed record ToolResultStatusHoles(string Outcome, string Result);
