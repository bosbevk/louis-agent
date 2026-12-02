namespace LouisAgent.Core.Pricing.Messages.Holes.Rates;

/// <summary>Where the exchange rates were looked for and weren't, and the currency costs stay in.</summary>
public sealed record NoRatesHoles(string Path, string Base);
