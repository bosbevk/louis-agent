using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Pricing.Rates.Mappers;

namespace LouisAgent.Core.Tests.Pricing.Rates.Mappers;

/// <summary>
/// A mapper turns a provider's reply into our rates.json format, chosen by the rates' format setting; only that format
/// is read (ExchangeRatesTests).
/// </summary>
public class RatesMappersTests
{
    /// <summary>A real reply from Frankfurter's latest rates for the dollar, cut to four currencies.</summary>
    private const string FrankfurterReply = """
                                            {"amount":1.0,"base":"USD","date":"2026-10-09",
                                             "rates":{"EUR":0.89238,"GBP":0.75641,"JPY":158.25,"ZAR":16.5331}}
                                            """;

    /// <summary>Rates in our own format, with the comments and trailing commas it allows.</summary>
    private const string OurFormat = """
        // comments are allowed, as in prices.json
        { "as_of": "2026-10-09", "base": "USD", "source": "test", "rates": { "ZAR": 16.5331, "EUR": 0.89238, } }
        """;

    /// <summary>Frankfurter's real reply reads as our rates, named for where they came from.</summary>
    [Test]
    public void FrankfurterMapper_RealReply_BecomesOurFormat()
    {
        string json = new FrankfurterRatesMapper().ToRatesJson(FrankfurterReply, "test");
        ExchangeRates rates = ExchangeRates.Parse(json, "test");

        Assert.Multiple(() =>
        {
            Assert.That((rates.AsOf, rates.Base, rates.Source),
                Is.EqualTo(("2026-10-09", "USD", "frankfurter (ECB reference rates)")));
            Assert.That(rates.Rates, Has.Count.EqualTo(4));
            Assert.That(rates.RateFor("ZAR"), Is.EqualTo(16.5331m));
        });
    }

    /// <summary>A reply for a hundred dollars gives the rates for one, as ours always are.</summary>
    [Test]
    public void FrankfurterMapper_AmountOtherThanOne_GivesRatesPerOneUnit()
    {
        const string reply = """{"amount":100.0,"base":"USD","date":"2026-10-09","rates":{"ZAR":1653.31}}""";

        ExchangeRates rates = ExchangeRates.Parse(new FrankfurterRatesMapper().ToRatesJson(reply, "test"), "test");

        Assert.That(rates.RateFor("ZAR"), Is.EqualTo(16.5331m));
    }

    /// <summary>A reply that isn't Frankfurter's is refused, naming where it came from.</summary>
    [Test]
    public void FrankfurterMapper_NotItsFormat_ThrowsNamingTheSource() =>
        Assert.That(() => new FrankfurterRatesMapper().ToRatesJson("""{"error":"not found"}""", "https://x/rates"),
            Throws.TypeOf<InvalidDataException>().With.Message.Contains("https://x/rates"));

    /// <summary>Our own format passes through as it came.</summary>
    [Test]
    public void RatesJsonMapper_PassesOurFormatThrough() =>
        Assert.That(new RatesJsonMapper().ToRatesJson(OurFormat, "test"), Is.SameAs(OurFormat));

    /// <summary>Each format gets the mapper that reads it.</summary>
    [TestCase(RatesFormat.Frankfurter, typeof(FrankfurterRatesMapper))]
    [TestCase(RatesFormat.RatesJson, typeof(RatesJsonMapper))]
    public void RatesMappers_ChooseByFormat(RatesFormat format, Type expected) =>
        Assert.That(RatesMappers.For(format), Is.TypeOf(expected));
}
