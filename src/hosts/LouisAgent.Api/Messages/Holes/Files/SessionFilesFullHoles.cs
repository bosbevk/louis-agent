namespace LouisAgent.Api.Messages.Holes.Files;

/// <summary>
/// A file that would take a session's files past their limit: its name, what they would come to in megabytes, and the
/// most a session keeps, as the host set it.
/// </summary>
public sealed record SessionFilesFullHoles(string Name, string Megabytes, string Max);
