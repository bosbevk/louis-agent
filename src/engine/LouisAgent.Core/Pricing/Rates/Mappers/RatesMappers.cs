using LouisAgent.Composition.Messages;
using System.Globalization;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Pricing.Messages;
using LouisAgent.Core.Pricing.Messages.Holes.Rates.Formats;

namespace LouisAgent.Core.Pricing.Rates.Mappers;

/// <summary>The mapper for an <c>Agent:RatesFormat</c> value.</summary>
public static class RatesMappers
{
    /// <summary>The mapper the format names, Frankfurter's when none is named; an unknown one throws.</summary>
    public static IRatesMapper For(string? format) =>
        (format ?? FrankfurterRatesMapper.FormatName).ToLower(CultureInfo.InvariantCulture) switch
        {
            FrankfurterRatesMapper.FormatName => new FrankfurterRatesMapper(),
            RatesJsonMapper.FormatName => new RatesJsonMapper(),
            _ => throw Unknown(format),
        };

    /// <summary>The refusal of a format no mapper reads, naming the two there are.</summary>
    private static InvalidDataException Unknown(string? format)
    {
        var unknown = new RatesFormatUnknownHoles(FrankfurterRatesMapper.FormatName, RatesJsonMapper.FormatName,
            format);
        return new InvalidDataException(MessageText.Format(PricingErrorMessage.RatesFormatUnknown, unknown));
    }
}
