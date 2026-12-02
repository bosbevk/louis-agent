using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Messages;
using LouisAgent.Core.Pricing.Messages.Holes.Rates;
using LouisAgent.Core.Pricing.Rates.Mappers;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Pricing.Rates;

/// <summary>
/// The exchange rates a host loads at start-up: from their address when its reply is usable and in time, else the
/// file, always from the right base.
/// </summary>
public static class ExchangeRatesLoader
{
    private static readonly ILogger Log = AgentLogging.For<ExchangeRates>();

    /// <summary>
    /// Exchange rates for showing costs in another currency: from <c>Agent:RatesUrl</c> (Frankfurter by default),
    /// turned into ours by <c>Agent:RatesFormat</c>'s mapper, else from <c>Agent:RatesFile</c>; empty, with a warning,
    /// if there's neither. A fault in the address's reply is the provider's, so it warns and uses the file, while a
    /// rates file that isn't valid or isn't from <paramref name="baseCurrency"/> is ours, so it stops the start, since
    /// costs at a wrong rate are worse than none.
    /// </summary>
    /// <param name="agent">Where the rates are: their address and its format, or their file.</param>
    /// <param name="baseCurrency">The price table's currency; the rates must be from it.</param>
    /// <param name="limits">The host's limits, of which the rates' address reads how long it is waited for.</param>
    /// <param name="handler">For tests: answers the rates' address.</param>
    public static ExchangeRates Load(AgentOptions agent, string baseCurrency, HostLimits limits,
        HttpMessageHandler? handler = null)
    {
        IRatesMapper mapper = RatesMappers.For(agent.RatesFormat);
        if (agent.RatesUrl is { } ratesUrl && FromAddress(ratesUrl, mapper, baseCurrency, limits, handler) is
            { } fromUrl)
            return fromUrl;

        if (agent.RatesFile is not { } path)
        {
            var unset = new NoRatesFileSetHoles(baseCurrency);
            Log.Log(LogLevel.Warning, PricingLogMessage.NoRatesFileSet, unset);
            return ExchangeRates.Empty;
        }

        ExchangeRates rates = ExchangeRates.Load(path);
        if (rates.IsEmpty)
        {
            var none = new NoRatesHoles(path, baseCurrency);
            Log.Log(LogLevel.Warning, PricingLogMessage.NoRates, none);
            return rates;
        }

        CheckBase(rates, baseCurrency, path);
        var fromFile = new RatesLoadedHoles(path, rates.AsOf, rates.Rates.Count);
        Log.Log(LogLevel.Information, PricingLogMessage.RatesLoaded, fromFile);
        return rates;
    }

    /// <summary>
    /// The rates the address answers, or none when its reply can't be used, so the file is read instead. An address
    /// that isn't one throws.
    /// </summary>
    private static ExchangeRates? FromAddress(string ratesUrl, IRatesMapper mapper, string baseCurrency,
        HostLimits limits, HttpMessageHandler? handler)
    {
        var invalid = new RatesUrlInvalidHoles(ratesUrl);
        if (!Uri.TryCreate(ratesUrl, UriKind.Absolute, out Uri? url) || url.Scheme is not ("http" or "https"))
            throw new InvalidDataException(MessageText.Format(PricingErrorMessage.RatesUrlInvalid, invalid));

        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = limits.RatesUrlTimeout;
        try
        {
            // Start-up is synchronous in every host; the call is bounded by the wait above.
            ExchangeRates fromUrl = ExchangeRates.LoadAsync(http, url, mapper).GetAwaiter().GetResult();
            CheckBase(fromUrl, baseCurrency, url.ToString());
            var loaded = new RatesLoadedHoles(url.ToString(), fromUrl.AsOf, fromUrl.Rates.Count);
            Log.Log(LogLevel.Information, PricingLogMessage.RatesLoaded, loaded);
            return fromUrl;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException
                                       or WrongBaseException)
        {
            // A third party's reply changing shape, its currency, or being down, never stops an agent: the rates
            // file keeps working. (Frankfurter's v2 reads ?from= as a date, so a v1 alias dropped would answer in
            // EUR.)
            var unusable = new RatesUrlUnusableHoles(url.ToString(), ex.Message);
            Log.Log(LogLevel.Warning, PricingLogMessage.RatesUrlUnusable, unusable);
            return null;
        }
    }

    /// <summary>Rates from another currency than the price table's would convert every cost wrongly.</summary>
    private static void CheckBase(ExchangeRates rates, string baseCurrency, string source)
    {
        var wrongBase = new RatesWrongBaseHoles(source, rates.Base, baseCurrency);
        if (!string.Equals(rates.Base, baseCurrency, StringComparison.OrdinalIgnoreCase))
            throw new WrongBaseException(MessageText.Format(PricingErrorMessage.RatesWrongBase, wrongBase));
    }
}
