namespace LouisAgent.Acp.Messages.Holes.UserText;

/// <summary>A prompt's turn that failed, as Rider is told: the kind of exception, and its message.</summary>
public sealed record PromptFailedHoles(string ErrorType, string Reason);
