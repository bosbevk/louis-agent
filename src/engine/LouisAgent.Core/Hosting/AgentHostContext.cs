using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Usage.Sinks;

namespace LouisAgent.Core.Hosting;

/// <summary>
/// Everything a host's program needs once the start-up has run: the engines, the settings, the prices.
/// </summary>
/// <param name="Prices">
/// The price table the usage ledger prices with (LouisAgent.Api also serves it at GET /v1/prices).
/// </param>
/// <param name="Rates">
/// Exchange rates from the price table's currency, for showing costs in another currency (F14).
/// </param>
/// <param name="Display">
/// The currency costs are shown in (F14): HOST_CULTURE's region, DISPLAY_CURRENCY, or as charged.
/// </param>
/// <param name="Engine">The host's own engine: every toolset this instance can load (CLI, ACP server).</param>
/// <param name="Engines">
/// One engine per toolset profile (F5), for hosts whose sessions choose their toolsets (the API).
/// </param>
/// <param name="Spending">
/// What the ledger has counted so far, for a budget to read (F7.2); none when there is no ledger.
/// </param>
public sealed record AgentHostContext(
    AgentEngine Engine,
    LlmOptions Llm,
    AgentOptions Agent,
    PriceTable Prices,
    ExchangeRates Rates,
    DisplayCurrency Display,
    AgentEngineFactory Engines,
    SpendTally? Spending = null);
