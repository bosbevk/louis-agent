namespace LouisAgent.Api.Messages.Holes.Opening;

/// <summary>A stored chat this host can't open right now, and why.</summary>
public sealed record StoredChatNotOpenedHoles(string Session, string Reason);
