namespace LouisAgent.Api.Messages.Holes.Files;

/// <summary>
/// A file over the limit: its name, its size in megabytes, and the most a file may weigh, as the host set it.
/// </summary>
public sealed record SessionFileTooLargeHoles(string Name, string Megabytes, string Max);
