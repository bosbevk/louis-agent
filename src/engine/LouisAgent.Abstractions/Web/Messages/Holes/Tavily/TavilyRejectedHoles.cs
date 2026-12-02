namespace LouisAgent.Abstractions.Web.Messages.Holes.Tavily;

/// <summary>What Tavily said when it rejected the request.</summary>
public sealed record TavilyRejectedHoles(string Detail);
