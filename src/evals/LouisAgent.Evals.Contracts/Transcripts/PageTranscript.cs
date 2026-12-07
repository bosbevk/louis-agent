namespace LouisAgent.Evals.Contracts.Transcripts;

/// <summary>
/// The page a turn's ask was sent with, whole, so whoever reads the turn later sees what the person saw. The agent
/// is given its words only up to its host's page length.
/// </summary>
/// <param name="Url">The page's address.</param>
/// <param name="Title">The page's title.</param>
/// <param name="Text">The page's words.</param>
public sealed record PageTranscript(string? Url, string? Title, string? Text);
