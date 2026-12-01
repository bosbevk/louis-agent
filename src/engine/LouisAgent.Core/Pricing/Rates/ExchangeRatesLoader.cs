using LouisAgent.Composition.Logging;
using LouisAgent.Composition.Messages;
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
    /// turned into our rates.json format by <c>Agent:RatesFormat</c>'s mapper; if that can't be fetched or read within
    /// the host's wait, from <c>Agent:RatesFile</c> or config/rates.json; empty, with a warning, if there's neither.
    /// Failures are sorted by who can fix them: anything wrong with the address's reply (down, a new shape, or rates
    /// from another currency) is the provider's, so it warns and uses the file; a rates file that isn't valid, or whose
    /// base isn't <paramref name="baseCurrency"/>, is our own configuration, so it throws: costs converted at a wrong
    /// rate are worse than not starting.
    /// </summary>
    /// <param name="agent">Where the rates are: their address and its format, or their file.</param>
    /// <param name="baseCurrency">The price table's currency; the rates must be from it.</param>
    /// <param name="handler">For tests: answers the rates' address.</param>
    /// <param name="limits">The host's waits; today's when none are given.</param>
    public static ExchangeRates Load(AgentOptions agent, string baseCurrency = "USD",
        HttpMessageHandler? handler = null, HostLimits? limits = null)
    {
        IRatesMapper mapper = RatesMappers.For(agent.RatesFormat);
        if (agent.RatesUrl is { } ratesUrl)
        {
            var invalid = new RatesUrlInvalidHoles(ratesUrl);
            if (!Uri.TryCreate(ratesUrl, UriKind.Absolute, out Uri? url) || url.Scheme is not ("http" or "https"))
                throw new InvalidDataException(MessageText.Format(PricingErrorMessage.RatesUrlInvalid, invalid));

            using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            http.Timeout = (limits ?? new HostLimits()).RatesUrlTimeout;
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
            }
        }

        string? path = agent.RatesFile
                       ?? (EnvFile.FindConfigDirectory(Environment.CurrentDirectory) is { } configDir
                           ? Path.Combine(configDir, "rates.json")
                           : null);
        ExchangeRates rates = path is null ? ExchangeRates.Empty : ExchangeRates.Load(path);
        if (rates.IsEmpty)
        {
            var none = new NoRatesHoles(path ?? "config/rates.json", baseCurrency);
            Log.Log(LogLevel.Warning, PricingLogMessage.NoRates, none);
            return rates;
        }

        CheckBase(rates, baseCurrency, path!);
        var fromFile = new RatesLoadedHoles(path!, rates.AsOf, rates.Rates.Count);
        Log.Log(LogLevel.Information, PricingLogMessage.RatesLoaded, fromFile);
        return rates;
    }

    /// <summary>Rates from another currency than the price table's would convert every cost wrongly.</summary>
    private static void CheckBase(ExchangeRates rates, string baseCurrency, string source)
    {
        var wrongBase = new RatesWrongBaseHoles(source, rates.Base, baseCurrency);
        if (!string.Equals(rates.Base, baseCurrency, StringComparison.OrdinalIgnoreCase))
            throw new WrongBaseException(MessageText.Format(PricingErrorMessage.RatesWrongBase, wrongBase));
    }
}
