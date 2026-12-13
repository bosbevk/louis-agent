namespace LouisAgent.Api.Messages.Holes.Pairs;

/// <summary>A stored chat that can't be read back, which of its fields failed, and the words stored there.</summary>
public sealed record StoredChatUnreadableHoles(string Session, string Field, string Words);
