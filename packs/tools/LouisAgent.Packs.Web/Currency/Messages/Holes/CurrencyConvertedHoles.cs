namespace LouisAgent.Packs.Web.Currency.Messages.Holes;

/// <summary>
/// An amount converted: what it was, in what, what it comes to, in what, at which rate, and whose rates of which
/// day.
/// </summary>
public sealed record CurrencyConvertedHoles(
    string Amount,
    string From,
    string Result,
    string To,
    string Rate,
    string AsOf,
    string Source);
