namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;

/// <summary>The key of the list limit, its value, and the connect limit it is shorter than.</summary>
public sealed record ListLimitShorterThanConnectHoles(string Key, TimeSpan ListTimeout, TimeSpan ConnectTimeout);
