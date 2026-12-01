namespace LouisAgent.Acp.Messages.Holes.Log.Paths;

/// <summary>The mount root a file was found under by its last folders, and the file.</summary>
public sealed record MatchingFileHoles(string Root, string File);
