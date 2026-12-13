using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Pricing;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Web.Currency.Messages;
using LouisAgent.Packs.Web.Currency.Messages.Holes;

namespace LouisAgent.Packs.Web.Currency;

/// <summary>
/// Converting amounts at the day's rates: listed by the web toolset, since a
/// price found on the web is what gets converted, but no web of its own.
/// </summary>
public sealed class CurrencyTools(ICurrencyRates? rates = null)
{
    /// <summary>The day's rates the host loaded, if it loaded any.</summary>
    private readonly ICurrencyRates? _rates = rates;

    /// <summary>An amount converted from one currency to another at the day's rates.</summary>
    [Description(
        "Convert an amount between currencies at the day's reference rates (the same rates the app shows costs in). " +
        "Codes like ZAR, USD, EUR, GBP.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ConvertCurrency(
        [Description("The amount to convert")] decimal amount,
        [Description("The currency it's in, e.g. ZAR")] [ReadableInAudit]
        string from,
        [Description("The currency to convert to, e.g. USD")] [ReadableInAudit]
        string to)
    {
        if (_rates is null || _rates.IsEmpty) return MessageText.Format(CurrencyToolMessage.RatesUnavailable);
        string fromCode = (from ?? "").Trim().ToUpperInvariant(), toCode = (to ?? "").Trim().ToUpperInvariant();
        string known = string.Join(", ", _rates.Rates.Keys.Append(_rates.Base).Order());
        var fromUnknown = new CurrencyUnknownHoles(from, known);
        if (_rates.RateFor(fromCode) is not { } fromRate || fromRate == 0)
            return MessageText.Format(CurrencyToolMessage.CurrencyUnknown, fromUnknown);
        var toUnknown = new CurrencyUnknownHoles(to, known);
        if (_rates.RateFor(toCode) is not { } toRate)
            return MessageText.Format(CurrencyToolMessage.CurrencyUnknown, toUnknown);

        // Rates are base → currency, so from → to goes through the base.
        decimal rate = toRate / fromRate;
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        var converted = new CurrencyConvertedHoles(amount.ToString("N2", invariant), fromCode,
            (amount * rate).ToString("N2", invariant), toCode, rate.ToString("0.######", invariant), _rates.AsOf,
            _rates.Source ?? "rates.json");
        return MessageText.Format(CurrencyToolMessage.CurrencyConverted, converted);
    }
}
