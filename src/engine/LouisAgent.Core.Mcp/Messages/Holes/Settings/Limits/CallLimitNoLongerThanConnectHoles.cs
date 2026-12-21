namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;

/// <summary>
/// The key of the call limit and its value, and the key and value of the connect limit it doesn't outlast.
/// </summary>
public sealed record CallLimitNoLongerThanConnectHoles(
    string Key,
    TimeSpan CallTimeout,
    string ConnectKey,
    TimeSpan ConnectTimeout);
