
using LouisAgent.Composition.Logging;
using System.Globalization;
using System.Text.RegularExpressions;
using LouisAgent.Core.Config;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Pricing.Messages;
using LouisAgent.Core.Pricing.Messages.Holes;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Pricing.Rates;
/// <summary>
/// The currency costs are shown in, with the rate from the price table's currency and that rate's date. Costs are
/// only converted for display: the ledger keeps what was charged.
/// </summary>
/// <param name="Code">ISO 4217 code, e.g. ZAR.</param>
/// <param name="Symbol">How amounts are written, e.g. R (from .NET's region data); the code when there's none.</param>
/// <param name="Rate">
/// How much of <see cref="Code"/> one unit of <see cref="Base"/> buys; 1 when not converting.
/// </param>
/// <param name="RateAsOf">The rate's date; null when not converting.</param>
/// <param name="Base">The price table's currency, what costs are charged in.</param>
/// <param name="Source">What chose the currency, for the start-up log: e.g. "Agent:HostCulture en-ZA".</param>
public sealed partial record DisplayCurrency(
    string Code,
    string Symbol,
    decimal Rate,
    string? RateAsOf,
    string Base,
    string Source)
{
    private static readonly ILogger Log = AgentLogging.For<DisplayCurrency>();

    /// <summary>Whether costs are converted, i.e. shown in another currency than they were charged in.</summary>
    public bool Converts => !string.Equals(Code, Base, StringComparison.OrdinalIgnoreCase);

    /// <summary>No conversion: costs in the price table's currency.</summary>
    public static DisplayCurrency Charged(string baseCurrency) =>
        new(baseCurrency, SymbolFor(baseCurrency), 1m, null, baseCurrency, "price table");

    /// <summary>
    /// Chooses the currency: <c>Agent:DisplayCurrency</c> → <c>Agent:HostCulture</c>'s region → the process's
    /// culture's region (only when it isn't the invariant culture, so never in a container) → the price table's
    /// currency. A currency with no rate is shown in the price table's currency, with a warning, never at a guessed
    /// rate.
    /// </summary>
    /// <param name="processCulture">
    /// For tests: the process's culture (default: <see cref="CultureInfo.CurrentCulture"/>).
    /// </param>
    public static DisplayCurrency Resolve(AgentOptions agent, string baseCurrency, ExchangeRates rates,
        CultureInfo? processCulture = null)
    {
        CultureInfo process = processCulture ?? CultureInfo.CurrentCulture;
        (string Code, string Symbol, string Source)? chosen =
            FromSetting(agent.DisplayCurrency)
            ?? FromCulture(agent.HostCulture, "Agent:HostCulture")
            ?? FromCulture(process, $"the culture {process.Name}");

        if (chosen is not { } choice || string.Equals(choice.Code, baseCurrency, StringComparison.OrdinalIgnoreCase))
            return Charged(baseCurrency);

        if (rates.RateFor(choice.Code) is not { } rate)
        {
            var noRate = new DisplayCurrencyHasNoRateHoles(choice.Code, choice.Source, baseCurrency);
            Log.Log(LogLevel.Warning, PricingLogMessage.DisplayCurrencyHasNoRate, noRate);
            return Charged(baseCurrency);
        }

        return new DisplayCurrency(choice.Code, DistinctSymbol(choice.Code, choice.Symbol, baseCurrency), rate,
            rates.AsOf,
            baseCurrency, choice.Source);
    }

    /// <summary>
    /// <paramref name="symbol"/>, unless it's the price table's own symbol for another currency: .NET writes AUD, CAD
    /// and NZD as "$" too, and "$0.10" in Australian dollars beside "$0.0021 charged" would read as US dollars. Then
    /// the code is used instead ("0.10 AUD").
    /// </summary>
    public static string DistinctSymbol(string code, string symbol, string baseCurrency) =>
        !string.Equals(code, baseCurrency, StringComparison.OrdinalIgnoreCase) && symbol == SymbolFor(baseCurrency)
            ? code
            : symbol;

    /// <summary>
    /// The start-up log line, e.g. "ZAR (R) from Agent:HostCulture en-ZA at 16.5331 ZAR/USD, as of 2026-10-09".
    /// </summary>
    public override string ToString()
    {
        string rate = Rate.ToString(CultureInfo.InvariantCulture);
        return Converts
            ? $"{Code} ({Symbol}) from {Source} at {rate} {Code}/{Base}, as of {RateAsOf}"
            : $"{Code} (as charged)";
    }

    private static (string, string, string)? FromSetting(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        string upper = code.Trim().ToUpperInvariant();
        if (CurrencyCode().IsMatch(upper)) return (upper, SymbolFor(upper), "Agent:DisplayCurrency");

        var notACode = new DisplayCurrencyNotACodeHoles(code);
        Log.Log(LogLevel.Warning, PricingLogMessage.DisplayCurrencyNotACode, notACode);
        return null;
    }

    /// <summary>
    /// The currency of the named culture's region, said to come from its setting; a culture with no region, or one .NET
    /// doesn't know, is warned of and gives none.
    /// </summary>
    private static (string, string, string)? FromCulture(string? name, string setting)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        try
        {
            if (FromCulture(CultureInfo.GetCultureInfo(name.Trim()), $"{setting} {name.Trim()}") is { } chosen)
                return chosen;
            var noRegion = new CultureHasNoRegionHoles(setting, name);
            Log.Log(LogLevel.Warning, PricingLogMessage.CultureHasNoRegion, noRegion);
            return null;
        }
        catch (CultureNotFoundException)
        {
            var unknown = new CultureUnknownHoles(setting, name);
            Log.Log(LogLevel.Warning, PricingLogMessage.CultureUnknown, unknown);
            return null;
        }
    }

    /// <summary>
    /// The currency of <paramref name="culture"/>'s region; none for the invariant or a neutral culture.
    /// </summary>
    private static (string, string, string)? FromCulture(CultureInfo culture, string source)
    {
        if (culture.Name.Length == 0 || culture.IsNeutralCulture) return null;
        try
        {
            var region = new RegionInfo(culture.Name);
            return (region.ISOCurrencySymbol, region.CurrencySymbol, source);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// The symbol for a currency code: the price table's dollar keeps its "$"; otherwise the symbol of the first
    /// culture (by name) whose region uses it, e.g. ZAR → R, EUR → €; the code itself when .NET knows none.
    /// </summary>
    internal static string SymbolFor(string code)
    {
        if (code == "USD") return "$";
        return CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(c =>
            {
                try
                {
                    return new RegionInfo(c.Name);
                }
                catch (ArgumentException)
                {
                    return null;
                }
            })
            .FirstOrDefault(r => r?.ISOCurrencySymbol == code)?.CurrencySymbol ?? code;
    }

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyCode();
}
