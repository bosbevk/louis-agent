namespace LouisAgent.Core.Pricing.Messages.Holes.Rates;

/// <summary>The rates' address whose answer couldn't be used, and why.</summary>
public sealed record RatesUrlUnusableHoles(string Url, string Reason);
