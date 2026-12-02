namespace LouisAgent.Core.Pricing.Messages.Holes.Prices.Table;

/// <summary>Where the price table came from, and the model whose long-prompt threshold isn't above zero.</summary>
public sealed record PriceTableLongPromptNotPositiveHoles(string Source, string Model);
