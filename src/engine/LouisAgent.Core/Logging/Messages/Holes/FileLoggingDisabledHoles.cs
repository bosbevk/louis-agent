namespace LouisAgent.Core.Logging.Messages.Holes;

/// <summary>The log directory that couldn't be used, and why.</summary>
public sealed record FileLoggingDisabledHoles(string? Directory, string Reason);
