using LouisAgent.Packs.Web.Currency.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Packs.Web.Currency.Messages;

/// <summary>
/// What the currency tool tells the model: what went wrong and what to do instead. Each member is named for what
/// happened, its <c>[Description]</c> is the text, and its named holes are the record it names, filled by
/// <c>MessageText.Format</c>.
/// </summary>
public enum CurrencyToolMessage
{
    [Description("""
                 No exchange rates are loaded on this instance (Agent:RatesUrl or Agent:RatesFile), so amounts can't be converted.
                 """)]
    RatesUnavailable,

    [Description("No rate for '{Currency}'. Known currencies: {Known}.")]
    [Holes(typeof(CurrencyUnknownHoles))]
    CurrencyUnknown,

    [Description("{Amount} {From} = {Result} {To} (1 {From} = {Rate} {To}; rates of {AsOf}, {Source}).")]
    [Holes(typeof(CurrencyConvertedHoles))]
    CurrencyConverted,
}
