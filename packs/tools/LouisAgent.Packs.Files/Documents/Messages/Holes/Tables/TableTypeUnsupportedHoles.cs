namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Tables;

/// <summary>A file ReadTable can't read: its extension, and the ones it can.</summary>
public sealed record TableTypeUnsupportedHoles(string Extension, string Supported);
