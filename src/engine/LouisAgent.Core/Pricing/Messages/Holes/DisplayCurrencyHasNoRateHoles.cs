namespace LouisAgent.Core.Pricing.Messages.Holes;

/// <summary>A display currency with no rate: its code, what chose it, and the currency costs stay in.</summary>
public sealed record DisplayCurrencyHasNoRateHoles(string Code, string Source, string Base);
