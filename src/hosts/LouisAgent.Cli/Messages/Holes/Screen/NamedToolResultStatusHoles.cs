namespace LouisAgent.Cli.Messages.Holes.Screen;

/// <summary>
/// How one of several calls open together ended, which call it was, and the first line of what came of it.
/// </summary>
internal sealed record NamedToolResultStatusHoles(string Outcome, string Call, string Result);
