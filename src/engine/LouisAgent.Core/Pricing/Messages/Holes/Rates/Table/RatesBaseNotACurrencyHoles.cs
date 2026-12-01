namespace LouisAgent.Core.Pricing.Messages.Holes.Rates.Table;

/// <summary>Where the exchange rates came from, and the base that isn't a currency code.</summary>
public sealed record RatesBaseNotACurrencyHoles(string Source, string Base);
