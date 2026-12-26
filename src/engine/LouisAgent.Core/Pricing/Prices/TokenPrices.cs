using System.Text.Json.Serialization;

namespace LouisAgent.Core.Pricing.Prices;

/// <summary>Prices for one kind of token use, in the table's currency per million tokens.</summary>
public class TokenPrices
{
    /// <summary>How many tokens a price is for.</summary>
    internal const decimal TokensPerPrice = 1_000_000m;

    [JsonRequired] public decimal Input { get; init; }
    [JsonRequired] public decimal Output { get; init; }
    [JsonRequired] public decimal CacheRead { get; init; }
    [JsonRequired, JsonPropertyName("cache_write_5m")] public decimal CacheWrite5m { get; init; }
    [JsonRequired, JsonPropertyName("cache_write_1h")] public decimal CacheWrite1h { get; init; }

    /// <summary>The dearer of the two prices a write to the cache can have.</summary>
    internal decimal DearestWrite => Math.Max(CacheWrite5m, CacheWrite1h);

    /// <summary>The dearest price a token of the prompt can have, whatever became of it.</summary>
    internal decimal DearestPrompt => Math.Max(DearestWrite, Math.Max(Input, CacheRead));

    /// <summary>Every price with its name in the table, for checking them.</summary>
    internal IEnumerable<(string Name, decimal Value)> All() =>
    [
        ("input", Input), ("output", Output), ("cache_read", CacheRead), ("cache_write_5m", CacheWrite5m),
        ("cache_write_1h", CacheWrite1h),
    ];
}
