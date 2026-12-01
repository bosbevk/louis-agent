namespace LouisAgent.Core.Pricing.Messages.Holes.Prices;

/// <summary>The prices' address given, which isn't an http or https one.</summary>
public sealed record PricesUrlInvalidHoles(string Url);
