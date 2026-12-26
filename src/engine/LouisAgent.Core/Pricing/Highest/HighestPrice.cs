using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Pricing.Highest;

/// <summary>
/// The most a request that ended early can have cost, for holding a limit. It is never a cost: the record's own stays
/// unknown.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class HighestPrice
{
    /// <summary>
    /// The highest price of this request, in the table's currency; none for one whose usage is known, or whose model
    /// has no price.
    /// </summary>
    public static decimal? For(UsageRecord record, PriceTable prices)
    {
        if (record.Most is not { Input: { } input, Output: { } output } most) return null;
        if (prices.Find(record.Model) is not { } price) return null;

        long read = most.CacheRead ?? 0;
        long written = most.CacheWrite ?? 0;
        TokenPrices tier = price.TierFor(input + read + written);

        // With nothing said of the cache, any of the prompt may have been written to it, the dearest way to send it.
        bool cacheCounted = most is { CacheRead: not null, CacheWrite: not null };
        decimal inputPrice = cacheCounted ? tier.Input : tier.DearestPrompt;
        // The same for a write whose lifetime nobody said.
        decimal writes = most.CacheWrite1h is { } forAnHour
            ? (written - forAnHour) * tier.CacheWrite5m + forAnHour * tier.CacheWrite1h
            : written * tier.DearestWrite;

        return (input * inputPrice + read * tier.CacheRead + writes + output * tier.Output) /
               TokenPrices.TokensPerPrice;
    }
}
