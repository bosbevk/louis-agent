namespace LouisAgent.Core.Logging.Messages.Holes;

/// <summary>A tool call the output limit cut off: the tool, the limit, and its arguments as far as they came.</summary>
public sealed record TruncatedToolCallHoles(string Tool, int MaxOutputTokens, string Arguments);
