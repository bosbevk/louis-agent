namespace LouisAgent.Core.Web.Abstractions.Messages.Holes.Fetch;

/// <summary>The most a fetched page may be, written as a person reads it, as "5 MB".</summary>
public sealed record FetchTooLargeHoles(string Size);
