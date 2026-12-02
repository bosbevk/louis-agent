namespace LouisAgent.Core.Pricing.Messages.Holes.Rates.Table;

/// <summary>Where the exchange rates came from, and why they couldn't be read.</summary>
public sealed record RatesNotRatesJsonHoles(string Source, string Reason);
