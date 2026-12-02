namespace LouisAgent.Core.Pricing.Messages.Holes.Prices;

/// <summary>The prices' address that couldn't be reached, and why.</summary>
public sealed record PricesUrlUnreachableHoles(string Url, string Reason);
