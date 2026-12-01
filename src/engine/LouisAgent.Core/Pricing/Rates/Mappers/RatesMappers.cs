using LouisAgent.Core.Config.Choices;

namespace LouisAgent.Core.Pricing.Rates.Mappers;

/// <summary>The mapper for an <c>Agent:RatesFormat</c> value.</summary>
public static class RatesMappers
{
    /// <summary>The mapper that reads the format named.</summary>
    public static IRatesMapper For(RatesFormat format) => format switch
    {
        RatesFormat.Frankfurter => new FrankfurterRatesMapper(),
        RatesFormat.RatesJson => new RatesJsonMapper(),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };
}
