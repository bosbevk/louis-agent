namespace LouisAgent.Core.Pricing.Messages.Holes.Prices;

/// <summary>Where the price table came from, its date when it has one, and how many models it prices.</summary>
public sealed record PricesLoadedHoles(string Source, string? AsOf, int Count);
