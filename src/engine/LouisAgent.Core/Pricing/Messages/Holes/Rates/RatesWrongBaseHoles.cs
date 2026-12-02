namespace LouisAgent.Core.Pricing.Messages.Holes.Rates;

/// <summary>Where the rates came from, the currency they're from, and the price table's they should be from.</summary>
public sealed record RatesWrongBaseHoles(string Source, string Base, string Currency);
