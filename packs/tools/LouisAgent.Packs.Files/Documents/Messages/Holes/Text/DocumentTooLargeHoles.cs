namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Text;

/// <summary>The most a document may weigh to be read, in megabytes.</summary>
public sealed record DocumentTooLargeHoles(int Megabytes);
