namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting;

/// <summary>The server whose answer wasn't whole in time, and how long it had.</summary>
public sealed record AnswerTookTooLongHoles(string Server, TimeSpan Limit);
