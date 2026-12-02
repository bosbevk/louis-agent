namespace LouisAgent.Core.Pricing.Messages.Holes.Rates.Table;

/// <summary>Where the exchange rates came from, and the currency whose rate isn't above zero.</summary>
public sealed record RateNotPositiveHoles(string Source, string Code);
