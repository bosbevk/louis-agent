namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;

/// <summary>The key of the limit, and the value it was set to.</summary>
public sealed record LimitNotPositiveHoles(string Key, string Value);
