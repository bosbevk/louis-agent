namespace LouisAgent.Core.Pricing.Prices;

/// <summary>One model's prices, optionally with a long-prompt tier (Claude Haiku 5.5: 5× above 100,000 tokens).</summary>
public sealed class ModelPrice : TokenPrices
{
    /// <summary>The dearer prices of a long prompt; null when the model has none.</summary>
    public LongPromptPrices? LongPrompt { get; init; }

    /// <summary>The prices a whole request pays, cache included, for a prompt of this many tokens.</summary>
    internal TokenPrices TierFor(long promptTokens) =>
        LongPrompt is { } longPrompt && promptTokens > longPrompt.AboveTokens ? longPrompt : this;
}
