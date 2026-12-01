using LouisAgent.Composition.Messages;
using LouisAgent.Core.Pricing.Messages.Holes.Prices;
using LouisAgent.Core.Pricing.Messages.Holes.Prices.Table;
using LouisAgent.Core.Pricing.Messages.Holes.Rates;
using LouisAgent.Core.Pricing.Messages.Holes.Rates.Formats;
using LouisAgent.Core.Pricing.Messages.Holes.Rates.Table;
using System.ComponentModel;

namespace LouisAgent.Core.Pricing.Messages;

/// <summary>Exception texts for the prices and rates area: what is wrong and how to fix it.</summary>
public enum PricingErrorMessage
{
    [Description("Exchange rates {Source} are not in rates.json format: {Reason}")]
    [Holes(typeof(RatesNotRatesJsonHoles))]
    RatesNotRatesJson,

    [Description("Exchange rates {Source} are empty.")]
    [Holes(typeof(RatesEmptyHoles))]
    RatesEmpty,

    [Description("Exchange rates {Source}: base '{Base}' is not a currency code.")]
    [Holes(typeof(RatesBaseNotACurrencyHoles))]
    RatesBaseNotACurrency,

    [Description("Exchange rates {Source}: '{Code}' is not a currency code.")]
    [Holes(typeof(RatesCodeNotACurrencyHoles))]
    RatesCodeNotACurrency,

    [Description("Exchange rates {Source}: the {Code} rate must be positive.")]
    [Holes(typeof(RateNotPositiveHoles))]
    RateNotPositive,

    [Description("Frankfurter rates {Source}: amount must be positive.")]
    [Holes(typeof(FrankfurterAmountNotPositiveHoles))]
    FrankfurterAmountNotPositive,

    [Description("Frankfurter rates {Source} are not in Frankfurter's format: {Reason}")]
    [Holes(typeof(FrankfurterNotItsFormatHoles))]
    FrankfurterNotItsFormat,

    [Description("Price table {Source} is not valid: {Reason}")]
    [Holes(typeof(PriceTableNotValidHoles))]
    PriceTableNotValid,

    [Description("Price table {Source} is empty.")]
    [Holes(typeof(PriceTableEmptyHoles))]
    PriceTableEmpty,

    [Description("Price table {Source}: '{Model}' has a negative {Price} price.")]
    [Holes(typeof(PriceTableNegativePriceHoles))]
    PriceTableNegativePrice,

    [Description("Price table {Source}: '{Model}' long_prompt.above_tokens must be positive.")]
    [Holes(typeof(PriceTableLongPromptNotPositiveHoles))]
    PriceTableLongPromptNotPositive,

    [Description("Agent:PricesUrl must be an http or https URL, got '{Url}'.")]
    [Holes(typeof(PricesUrlInvalidHoles))]
    PricesUrlInvalid,

    [Description("Agent:RatesUrl must be an http or https URL (or empty for none), got '{Url}'.")]
    [Holes(typeof(RatesUrlInvalidHoles))]
    RatesUrlInvalid,

    [Description("""
                 Exchange rates {Source} are from {Base}, but the price table is in {Currency}: set Agent:RatesUrl to rates from {Currency}.
                 """)]
    [Holes(typeof(RatesWrongBaseHoles))]
    RatesWrongBase,

    [Description("Agent:RatesFormat must be '{Frankfurter}' or '{Json}', got '{Format}'.")]
    [Holes(typeof(RatesFormatUnknownHoles))]
    RatesFormatUnknown,
}
