namespace LouisAgent.Acp.Messages.Holes.Log.Failures;

/// <summary>A failure: the kind of exception, and its message.</summary>
public sealed record FailureHoles(string ErrorType, string Reason);
