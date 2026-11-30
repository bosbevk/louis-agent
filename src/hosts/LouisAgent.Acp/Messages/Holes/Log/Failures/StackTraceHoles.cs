namespace LouisAgent.Acp.Messages.Holes.Log.Failures;

/// <summary>Where a failure happened: its stack trace, none when it was never thrown.</summary>
public sealed record StackTraceHoles(string? Trace);
