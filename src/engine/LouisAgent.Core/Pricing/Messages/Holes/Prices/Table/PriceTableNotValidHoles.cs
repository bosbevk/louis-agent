namespace LouisAgent.Core.Pricing.Messages.Holes.Prices.Table;

/// <summary>Where the price table came from, and why it couldn't be read.</summary>
public sealed record PriceTableNotValidHoles(string Source, string Reason);
