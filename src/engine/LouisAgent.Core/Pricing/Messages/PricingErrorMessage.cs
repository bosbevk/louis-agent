using LouisAgent.Composition.Messages;
using LouisAgent.Core.Pricing.Messages.Holes.Prices;
using LouisAgent.Core.Pricing.Messages.Holes.Rates;
using System.ComponentModel;

namespace LouisAgent.Core.Pricing.Messages;

/// <summary>Exception texts for the prices and rates area: what is wrong and how to fix it.</summary>
public enum PricingErrorMessage
{
    [Description("Exchange rates {Source} are not in rates.json format: {Reason}")]
    RatesNotRatesJson,

    [Description("Exchange rates {Source} are empty.")]
    RatesEmpty,

    [Description("Exchange rates {Source}: base '{Base}' is not a currency code.")]
    RatesBaseNotACurrency,

    [Description("Exchange rates {Source}: '{Code}' is not a currency code.")]
    RatesCodeNotACurrency,

    [Description("Exchange rates {Source}: the {Code} rate must be positive.")]
    RateNotPositive,

    [Description("Frankfurter rates {Source}: amount must be positive.")]
    FrankfurterAmountNotPositive,

    [Description("Frankfurter rates {Source} are not in Frankfurter's format: {Reason}")]
    FrankfurterNotItsFormat,

    [Description("Price table {Source} is not valid: {Reason}")]
    PriceTableNotValid,

    [Description("Price table {Source} is empty.")]
    PriceTableEmpty,

    [Description("Price table {Source}: '{Model}' has a negative {Price} price.")]
    PriceTableNegativePrice,

    [Description("Price table {Source}: '{Model}' long_prompt.above_tokens must be positive.")]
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
    RatesFormatUnknown,
}
