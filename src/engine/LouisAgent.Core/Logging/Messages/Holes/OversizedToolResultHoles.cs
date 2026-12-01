namespace LouisAgent.Core.Logging.Messages.Holes;

/// <summary>
/// A tool's answer too long to pass on: the tool, its size and what the guard did with it, and what it was asked,
/// as the log content setting shows it.
/// </summary>
public sealed record OversizedToolResultHoles(
    string Tool,
    int Chars,
    string Outcome,
    int ReturnedChars,
    string Arguments,
    string? UserRequest);
