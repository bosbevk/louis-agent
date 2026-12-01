namespace LouisAgent.Acp.Messages.Holes.Log.Failures;

/// <summary>A prompt's turn that failed, as the log tells it: the kind of exception, and its message.</summary>
public sealed record PromptFailedHoles(string ErrorType, string Reason);
