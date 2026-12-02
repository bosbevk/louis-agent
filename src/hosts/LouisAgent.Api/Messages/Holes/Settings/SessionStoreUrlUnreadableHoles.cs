namespace LouisAgent.Api.Messages.Holes.Settings;

/// <summary>A MongoDB address the driver couldn't read: what the driver said of it.</summary>
public sealed record SessionStoreUrlUnreadableHoles(string Reason);
