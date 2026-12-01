namespace LouisAgent.Core.Pricing.Messages.Holes.Rates.Formats;

/// <summary>Where the reply came from, and why it isn't Frankfurter's format.</summary>
public sealed record FrankfurterNotItsFormatHoles(string Source, string Reason);
