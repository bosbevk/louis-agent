namespace LouisAgent.Acp.Messages.Holes.Log.Failures;

/// <summary>What lay under a cancellation: the kind of exception, and its message.</summary>
public sealed record InnerExceptionHoles(string ErrorType, string Reason);
