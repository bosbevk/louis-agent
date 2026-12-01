namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Text;

/// <summary>The most a document may weigh to be read, as a size is written.</summary>
public sealed record DocumentTooLargeHoles(string Max);
