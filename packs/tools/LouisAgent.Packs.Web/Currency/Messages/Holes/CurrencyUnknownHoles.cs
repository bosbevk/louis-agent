namespace LouisAgent.Packs.Web.Currency.Messages.Holes;

/// <summary>The currency with no rate, and the ones that have one.</summary>
public sealed record CurrencyUnknownHoles(string Currency, string Known);
