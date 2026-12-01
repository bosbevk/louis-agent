namespace LouisAgent.Core.Pricing.Messages.Holes.Prices.Table;

/// <summary>Where the price table came from, the model, and which of its prices is below zero.</summary>
public sealed record PriceTableNegativePriceHoles(string Source, string Model, string Price);
