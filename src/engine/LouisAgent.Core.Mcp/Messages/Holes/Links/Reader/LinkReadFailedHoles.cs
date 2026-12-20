namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;

/// <summary>The reader that gave no result, and why, in our own words.</summary>
public sealed record LinkReadFailedHoles(string Tool, string Why);
