namespace LouisAgent.Core.Web.Abstractions.Messages.Holes.Searxng;

/// <summary>Why each of SearXNG's engines gave no answer.</summary>
public sealed record SearxngNoEngineAnsweredHoles(string Reasons);
