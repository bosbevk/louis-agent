namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting;

/// <summary>The server whose list wasn't whole in time, and how long it had.</summary>
public sealed record ListTookTooLongHoles(string Server, TimeSpan Limit);
