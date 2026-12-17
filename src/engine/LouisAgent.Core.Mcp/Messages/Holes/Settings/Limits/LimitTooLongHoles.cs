namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;

/// <summary>The key of the limit, its value, and the longest one that can be waited for.</summary>
public sealed record LimitTooLongHoles(string Key, TimeSpan Value, TimeSpan Longest);
