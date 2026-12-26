namespace LouisAgent.Api.Messages.Holes.Door;

/// <summary>How many messages a visitor's chat takes, told to a visitor whose chat has had them.</summary>
public sealed record VisitorChatFullHoles(int Limit);
