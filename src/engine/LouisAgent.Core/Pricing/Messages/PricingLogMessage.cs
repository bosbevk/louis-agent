using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Pricing.Messages.Holes;
using LouisAgent.Core.Pricing.Messages.Holes.Prices;
using LouisAgent.Core.Pricing.Messages.Holes.Rates;

namespace LouisAgent.Core.Pricing.Messages;

/// <summary>Log lines for the prices and rates, written to the console and the run file.</summary>
public enum PricingLogMessage
{
    [Description("Display currency: no {Code} rate (from {Source}); costs are shown in {Base}.")]
    [Holes(typeof(DisplayCurrencyHasNoRateHoles))]
    DisplayCurrencyHasNoRate,

    [Description("Agent:DisplayCurrency '{Code}' is not a currency code (e.g. ZAR); ignoring it.")]
    [Holes(typeof(DisplayCurrencyNotACodeHoles))]
    DisplayCurrencyNotACode,

    [Description("{Setting} '{Name}' names no region (use a specific culture such as en-ZA); ignoring it.")]
    [Holes(typeof(CultureHasNoRegionHoles))]
    CultureHasNoRegion,

    [Description("{Setting} '{Name}' is not a culture .NET knows; ignoring it.")]
    [Holes(typeof(CultureUnknownHoles))]
    CultureUnknown,

    [Description("Prices: {Source} (as of {AsOf}, {Count} models)")]
    [Holes(typeof(PricesLoadedHoles))]
    PricesLoaded,

    [Description("Prices: {Url} can't be reached ({Reason}); using the price file instead.")]
    [Holes(typeof(PricesUrlUnreachableHoles))]
    PricesUrlUnreachable,

    [Description("No price table at {Path}: usage is recorded without cost. Set Agent:PricesFile to price it.")]
    [Holes(typeof(NoPriceTableHoles))]
    NoPriceTable,

    [Description("No price table: Agent:PricesFile is unset, so usage is recorded without cost.")]
    NoPricesFileSet,

    [Description("""
                 No exchange rates: Agent:RatesUrl gave none and Agent:RatesFile is unset, so costs are shown in {Base}.
                 """)]
    [Holes(typeof(NoRatesFileSetHoles))]
    NoRatesFileSet,

    [Description("Rates: {Source} (as of {AsOf}, {Count} currencies)")]
    [Holes(typeof(RatesLoadedHoles))]
    RatesLoaded,

    [Description("Rates: {Url} can't be used ({Reason}); using the rates file instead.")]
    [Holes(typeof(RatesUrlUnusableHoles))]
    RatesUrlUnusable,

    [Description("No exchange rates at {Path}: costs are shown in {Base}.")]
    [Holes(typeof(NoRatesHoles))]
    NoRates,
}
