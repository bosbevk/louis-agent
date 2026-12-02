namespace LouisAgent.Core.Web.Abstractions.Messages.Holes.Tavily;

/// <summary>What Tavily said when its limit was reached.</summary>
public sealed record TavilyLimitHoles(string Detail);
