namespace LouisAgent.Core.Pricing.Messages.Holes.Rates;

/// <summary>Where the exchange rates came from, their date, and how many currencies they hold.</summary>
public sealed record RatesLoadedHoles(string Source, string AsOf, int Count);
