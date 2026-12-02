namespace LouisAgent.Core.Pricing.Messages.Holes.Rates.Table;

/// <summary>Where the exchange rates came from, and the code that isn't a currency.</summary>
public sealed record RatesCodeNotACurrencyHoles(string Source, string Code);
