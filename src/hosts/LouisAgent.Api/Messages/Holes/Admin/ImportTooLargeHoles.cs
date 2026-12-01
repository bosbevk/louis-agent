namespace LouisAgent.Api.Messages.Holes.Admin;

/// <summary>
/// An upload over the host's size: what its files come to in megabytes, and the most an upload takes, as the host set
/// it.
/// </summary>
public sealed record ImportTooLargeHoles(string Megabytes, string Max);
