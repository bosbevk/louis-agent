namespace LouisAgent.Acp.Messages.Holes.Log.Attachments;

/// <summary>A file Rider sent inline: where it came from, and how long it is.</summary>
public sealed record EmbeddedResourceHoles(string Uri, int Chars);
