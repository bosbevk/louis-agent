namespace LouisAgent.Core.Pricing.Rates.Mappers;

/// <summary>Our own format, passed through: for a host reading another louis-agent's <c>GET /v1/rates</c>.</summary>
public sealed class RatesJsonMapper : IRatesMapper
{
    /// <summary>The reply as it came, since it is ours already.</summary>
    public string ToRatesJson(string body, string source) => body;
}
