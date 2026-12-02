namespace LouisAgent.Core.Web.Abstractions.Messages.Holes.Tavily;

/// <summary>What Tavily said when it rejected the request.</summary>
public sealed record TavilyRejectedHoles(string Detail);
