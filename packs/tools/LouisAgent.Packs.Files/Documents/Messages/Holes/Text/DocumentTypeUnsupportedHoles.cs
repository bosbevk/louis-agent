namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Text;

/// <summary>A file ReadDocument can't read: its extension, and the ones it can.</summary>
public sealed record DocumentTypeUnsupportedHoles(string Extension, string Supported);
