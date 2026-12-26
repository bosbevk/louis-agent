using LouisAgent.Core.Pricing.Highest;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Tests.Pricing.Highest;

/// <summary>
/// The most a request that ended early can have cost: what was counted at its own price, what wasn't at the dearest
/// it could have been.
/// </summary>
public class HighestPriceTests
{
    /// <summary>
    /// Prices that are each a different power of ten a million, so a sum shows which were used; five times that over
    /// a thousand prompt tokens.
    /// </summary>
    private static readonly PriceTable Prices = new()
    {
        Models = new Dictionary<string, ModelPrice>
        {
            ["priced"] = new()
            {
                CacheRead = 1,
                Input = 10,
                CacheWrite5m = 100,
                CacheWrite1h = 1_000,
                Output = 10_000,
                LongPrompt = new LongPromptPrices
                {
                    AboveTokens = 1_000,
                    CacheRead = 5,
                    Input = 50,
                    CacheWrite5m = 500,
                    CacheWrite1h = 5_000,
                    Output = 50_000,
                },
            },
        },
    };

    /// <summary>The line of a request that ended early, with the most it can have used.</summary>
    private static UsageRecord Line(UsageTokens? most, string model = "priced") => new(
        At: DateTimeOffset.UnixEpoch, Round: 1, Purpose: UsagePurpose.Turn, Host: null, Session: null, Turn: null,
        Task: null, Run: null, Service: null, Model: model, Tokens: new UsageTokens(null, null, null, null, null),
        DurationMs: 1, Stop: "cancelled", Most: most);

    /// <summary>What a million of these would cost, so the prices above can be read off the answer.</summary>
    private static decimal? PerMillion(UsageTokens? most) => HighestPrice.For(Line(most), Prices) * 1_000_000;

    /// <summary>A counted prompt is priced kind by kind, and the reply at its longest.</summary>
    [Test]
    public void ACountedPrompt_IsPricedKindByKind()
    {
        // 2 in, 3 read, 4 written for five minutes and 5 for an hour, 6 out.
        Assert.That(PerMillion(new UsageTokens(2, 9, 3, 6, null, CacheWrite1h: 5)), Is.EqualTo(65_423));
    }

    /// <summary>Of a prompt nobody counted, every token may have been the dearest kind to send.</summary>
    [Test]
    public void AnUncountedPrompt_IsPricedAsTheDearestKind()
    {
        Assert.That(PerMillion(new UsageTokens(7, null, null, 1, null)), Is.EqualTo(17_000));
    }

    /// <summary>Writes with no lifetime said may all have been kept for the dearer one.</summary>
    [Test]
    public void WritesWithNoLifetime_ArePricedAtTheDearerOne()
    {
        Assert.That(PerMillion(new UsageTokens(0, 4, 0, 1, null)), Is.EqualTo(14_000));
    }

    /// <summary>A prompt over the line pays the long prompt's prices for all of it; one on the line doesn't.</summary>
    [TestCase(1_000, 20_000, TestName = "APromptOnTheLine_PaysTheUsualPrices")]
    [TestCase(1_001, 100_050, TestName = "APromptOverTheLine_PaysTheLongPromptsPrices")]
    public void ALongPrompt(int prompt, int expected)
    {
        Assert.That(PerMillion(new UsageTokens(prompt, 0, 0, 1, null)), Is.EqualTo(expected));
    }

    /// <summary>A model with no price has no highest price either: it is unknown, never free.</summary>
    [Test]
    public void AModelWithNoPrice_HasNone()
    {
        var most = new UsageTokens(7, null, null, 1, null);

        Assert.That(HighestPrice.For(Line(most, model: "unheard-of"), Prices), Is.Null);
    }

    /// <summary>A line with no bound has nothing to price.</summary>
    [Test]
    public void ALineWithNoBound_HasNone()
    {
        Assert.That(HighestPrice.For(Line(most: null), Prices), Is.Null);
    }
}
