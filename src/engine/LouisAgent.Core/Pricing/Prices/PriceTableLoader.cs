using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Messages;
using LouisAgent.Core.Pricing.Messages.Holes.Prices;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Pricing.Prices;

/// <summary>
/// The price table a host loads at start-up: from its address when that answers in time, else the file.
/// </summary>
public static class PriceTableLoader
{
    private static readonly ILogger Log = AgentLogging.For<PriceTable>();

    /// <summary>
    /// The price table: from <c>Agent:PricesUrl</c> when it is set and answers within the host's wait, otherwise from
    /// <c>Agent:PricesFile</c>; empty, with a warning, if there's none. A response or file that isn't a valid table
    /// throws.
    /// </summary>
    /// <param name="agent">Where the prices are: their address, or their file.</param>
    /// <param name="limits">The host's limits, of which the prices' address reads how long it is waited for.</param>
    /// <param name="handler">For tests: answers the prices' address.</param>
    public static PriceTable Load(AgentOptions agent, HostLimits limits, HttpMessageHandler? handler = null)
    {
        if (agent.PricesUrl is { } pricesUrl && FromAddress(pricesUrl, limits, handler) is { } fromUrl) return fromUrl;

        if (agent.PricesFile is not { } path)
        {
            Log.Log(LogLevel.Warning, PricingLogMessage.NoPricesFileSet);
            return PriceTable.Empty;
        }

        PriceTable prices = PriceTable.Load(path);
        if (prices.IsEmpty)
        {
            var none = new NoPriceTableHoles(path);
            Log.Log(LogLevel.Warning, PricingLogMessage.NoPriceTable, none);
            return prices;
        }

        var fromFile = new PricesLoadedHoles(path, prices.AsOf, prices.Models.Count);
        Log.Log(LogLevel.Information, PricingLogMessage.PricesLoaded, fromFile);
        return prices;
    }

    /// <summary>
    /// The price table the address answers, or none when it can't be reached in time, so the file is read instead. An
    /// address that isn't one, or a reply that isn't a valid table, throws.
    /// </summary>
    private static PriceTable? FromAddress(string pricesUrl, HostLimits limits, HttpMessageHandler? handler)
    {
        var invalid = new PricesUrlInvalidHoles(pricesUrl);
        if (!Uri.TryCreate(pricesUrl, UriKind.Absolute, out Uri? url) || url.Scheme is not ("http" or "https"))
            throw new InvalidDataException(MessageText.Format(PricingErrorMessage.PricesUrlInvalid, invalid));

        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = limits.PricesUrlTimeout;
        try
        {
            // Start-up is synchronous in every host; the call is bounded by the wait above.
            PriceTable fromUrl = PriceTable.LoadAsync(http, url).GetAwaiter().GetResult();
            var loaded = new PricesLoadedHoles(url.ToString(), fromUrl.AsOf, fromUrl.Models.Count);
            Log.Log(LogLevel.Information, PricingLogMessage.PricesLoaded, loaded);
            return fromUrl;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Pricing being unreachable never stops an agent: the local table keeps costs flowing.
            var unreachable = new PricesUrlUnreachableHoles(url.ToString(), ex.Message);
            Log.Log(LogLevel.Warning, PricingLogMessage.PricesUrlUnreachable, unreachable);
            return null;
        }
    }
}
