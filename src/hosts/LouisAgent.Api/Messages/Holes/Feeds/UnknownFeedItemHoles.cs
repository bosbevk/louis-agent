namespace LouisAgent.Api.Messages.Holes.Feeds;

/// <summary>An item a feed doesn't hold: the feed's name, and the item asked for.</summary>
public sealed record UnknownFeedItemHoles(string Name, string Id);
