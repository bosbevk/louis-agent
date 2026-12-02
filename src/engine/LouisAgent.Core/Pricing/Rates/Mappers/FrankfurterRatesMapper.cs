using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Pricing.Messages;
using LouisAgent.Core.Pricing.Messages.Holes.Rates.Formats;

namespace LouisAgent.Core.Pricing.Rates.Mappers;

/// <summary>
/// Reads <a href="https://frankfurter.dev">Frankfurter</a>'s reply, the ECB's free daily rates, as
/// <c>{"amount":1.0,"base":"USD","date":"2026-10-09","rates":{"ZAR":16.5331,…}}</c>. Its rates are always turned
/// into rates for one unit of the base, whatever amount it was asked for.
/// </summary>
public sealed class FrankfurterRatesMapper : IRatesMapper
{
    /// <summary>What our rates say they came from.</summary>
    private const string SourceName = "frankfurter (ECB reference rates)";

    /// <summary>How many decimals a rate keeps once it is divided down to one unit.</summary>
    private const int RateDecimals = 6;

    /// <summary>Frankfurter's reply in our format, or why it isn't Frankfurter's.</summary>
    public string ToRatesJson(string body, string source)
    {
        try
        {
            using JsonDocument reply = JsonDocument.Parse(body);
            JsonElement root = reply.RootElement;
            decimal amount = root.TryGetProperty("amount", out JsonElement given) ? given.GetDecimal() : 1m;
            if (amount <= 0)
            {
                var notPositive = new FrankfurterAmountNotPositiveHoles(source);
                throw new InvalidDataException(
                    MessageText.Format(PricingErrorMessage.FrankfurterAmountNotPositive, notPositive));
            }

            var rates = new ExchangeRates
            {
                AsOf = root.GetProperty("date").GetString() ?? "",
                Base = root.GetProperty("base").GetString() ?? "",
                Source = SourceName,
                Rates = root.GetProperty("rates").EnumerateObject()
                    .ToDictionary(rate => rate.Name, rate => PerUnit(rate.Value.GetDecimal(), amount)),
            };
            return rates.ToJson();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException
                                       or FormatException)
        {
            var notItsFormat = new FrankfurterNotItsFormatHoles(source, ex.Message);
            throw new InvalidDataException(
                MessageText.Format(PricingErrorMessage.FrankfurterNotItsFormat, notItsFormat), ex);
        }
    }

    /// <summary>A rate quoted for some amount of the base, as the rate for one unit of it.</summary>
    private static decimal PerUnit(decimal rate, decimal amount) =>
        decimal.Round(rate / amount, RateDecimals, MidpointRounding.AwayFromZero);
}
