using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using System.Globalization;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Usage.Sessions;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Pricing.Rates;

/// <summary>
/// The currency costs are shown in, chosen from the display currency setting, then the host's culture (the PC's
/// Windows culture, given to containers as a value), then the process's own culture, then the price table's.
/// </summary>
public class DisplayCurrencyTests
{
    /// <summary>Rates from dollars to rands, euros and pounds.</summary>
    private static readonly ExchangeRates Rates = ExchangeRates.Parse(
        """{ "as_of": "2026-10-09", "base": "USD", "rates": { "ZAR": 16.5331, "EUR": 0.89238, "GBP": 0.75641 } }""",
        "test");

    /// <summary>A container's culture: none of its own.</summary>
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>
    /// The display currency these settings pick for a dollar price table, on the process culture given (a
    /// container's when none is), and what it warned on stderr.
    /// </summary>
    private static (DisplayCurrency Display, string Stderr) Resolve(AgentOptions agent, CultureInfo? process = null,
        ExchangeRates? rates = null)
    {
        var stderr = new StringWriter();
        var original = Console.Error;
        Console.SetError(stderr);
        try
        {
            return (DisplayCurrency.Resolve(agent, "USD", rates ?? Rates, process ?? Invariant), stderr.ToString());
        }
        finally
        {
            Console.SetError(original);
        }
    }

    /// <summary>The host's culture en-ZA shows costs in rands, at the rate, and says where that came from.</summary>
    [Test]
    public void HostCulture_EnZa_IsRandsAtTheRate()
    {
        var (display, _) = Resolve(new AgentOptions { HostCulture = "en-ZA" });

        Assert.That(display,
            Is.EqualTo(new DisplayCurrency("ZAR", "R", 16.5331m, "2026-10-09", "USD", "Agent:HostCulture en-ZA")));
        Assert.That(display.Converts, Is.True);
        Assert.That(display.ToString(),
            Is.EqualTo("ZAR (R) from Agent:HostCulture en-ZA at 16.5331 ZAR/USD, as of 2026-10-09"));
    }

    /// <summary>A display currency set outright wins over the host's culture.</summary>
    [Test]
    public void DisplayCurrency_WinsOverTheCulture()
    {
        var (display, _) = Resolve(new AgentOptions
        {
            DisplayCurrency = "eur",
            HostCulture = "en-ZA"
        });

        Assert.That((display.Code, display.Symbol, display.Rate, display.Source),
            Is.EqualTo(("EUR", "€", 0.89238m, "Agent:DisplayCurrency")));
    }

    /// <summary>
    /// With nothing set, the process's own culture is used, as a host run natively on the PC has the Windows one.
    /// </summary>
    [Test]
    public void ProcessCulture_UsedWhenNothingIsSet()
    {
        var (display, _) = Resolve(new AgentOptions(), CultureInfo.GetCultureInfo("en-GB"));

        Assert.That((display.Code, display.Symbol, display.Source), Is.EqualTo(("GBP", "£", "the culture en-GB")));
    }

    /// <summary>
    /// A container with no host culture shows costs as charged, in the table's currency, without a warning.
    /// </summary>
    [Test]
    public void InvariantProcessCulture_NothingSet_IsTheTablesCurrency()
    {
        var (display, stderr) = Resolve(new AgentOptions());

        Assert.That(display, Is.EqualTo(DisplayCurrency.Charged("USD")));
        Assert.That(display.Converts, Is.False);
        Assert.That(stderr, Is.Empty);
    }

    /// <summary>A host culture in the table's own currency converts nothing.</summary>
    [Test]
    public void HostCulture_InTheTablesCurrency_DoesNotConvert()
    {
        var (display, _) = Resolve(new AgentOptions { HostCulture = "en-US" });

        Assert.That((display.Code, display.Symbol, display.Converts), Is.EqualTo(("USD", "$", false)));
    }

    /// <summary>
    /// A host culture with no region, or no culture at all, is warned about and passed over for the process's.
    /// </summary>
    [TestCase("en", "names no region")]
    [TestCase("not a culture!", "ignoring it")]
    public void HostCulture_NoRegion_WarnsAndFallsThrough(string name, string why)
    {
        var (display, stderr) = Resolve(new AgentOptions { HostCulture = name }, CultureInfo.GetCultureInfo("en-GB"));

        Assert.That(stderr, Does.Contain("[WARN] Agent:HostCulture").And.Contain(why));
        Assert.That(display.Code, Is.EqualTo("GBP"), "falls through to the process culture");
    }

    /// <summary>
    /// A display currency that isn't a currency code is warned about and passed over for the culture.
    /// </summary>
    [Test]
    public void DisplayCurrency_NotACode_WarnsAndFallsThrough()
    {
        var (display, stderr) = Resolve(new AgentOptions
        {
            DisplayCurrency = "rand",
            HostCulture = "en-ZA"
        });

        Assert.That(stderr, Does.Contain("[WARN] Agent:DisplayCurrency 'rand'"));
        Assert.That(display.Code, Is.EqualTo("ZAR"));
    }

    /// <summary>A currency with no rate is shown as charged, with a warning: never a guessed rate.</summary>
    [Test]
    public void NoRateForTheCurrency_ShownAsChargedWithAWarning()
    {
        var (display, stderr) = Resolve(new AgentOptions { DisplayCurrency = "CHF" });

        Assert.That(display, Is.EqualTo(DisplayCurrency.Charged("USD")));
        Assert.That(stderr, Does.Contain("[WARN] Display currency: no CHF rate"));
    }

    /// <summary>With no rates at all, costs are shown as charged.</summary>
    [Test]
    public void NoRatesAtAll_ShownAsCharged()
    {
        var (display, _) = Resolve(new AgentOptions { HostCulture = "en-ZA" }, rates: ExchangeRates.Empty);

        Assert.That(display.Converts, Is.False);
    }

    /// <summary>A currency's symbol comes from .NET's region data, and an unknown code is its own symbol.</summary>
    [TestCase("USD", "$")]
    [TestCase("ZAR", "R")]
    [TestCase("EUR", "€")]
    [TestCase("GBP", "£")]
    [TestCase("XYZ", "XYZ")]
    public void SymbolFor_FromDotNetsRegionData(string code, string symbol)
    {
        Assert.That(DisplayCurrency.SymbolFor(code), Is.EqualTo(symbol));
    }

    /// <summary>
    /// End to end: the host resolves the display currency from its culture and the tracked rates file (the fetch is
    /// off in tests), and the engine's usage lines and /usage are in it.
    /// </summary>
    [Test]
    public async Task AgentHostBuild_HostCultureEnZa_EveryLineInRands()
    {
        AgentOptions agent = TestPaths.Agent();
        agent.HostCulture = "en-ZA";
        agent.UsageLedger = false;
        // Named outright: config/ is only found next to a .env, which a fresh clone and CI don't have.
        agent.RatesFile = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/config", "rates.json");
        agent.PricesFile = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/config", "prices.json");

        AgentHostContext host = AgentHost.Build(new CoreSettings(agent, new LlmSettings(), new EngineLimits()),
            new NoModelFactory(), services: InMemoryAuditSink.Services);

        Assert.That((host.Display.Code, host.Display.Symbol, host.Display.Base), Is.EqualTo(("ZAR", "R", "USD")));
        Assert.That(host.Engine.Display, Is.SameAs(host.Display));

        UsageRecord charged = new(DateTimeOffset.UtcNow, 1, UsagePurpose.Turn, "cli", "s", 1, null, null, null,
            "claude-haiku-5-5",
            new UsageTokens(1_000, 0, 0, 100, null), 1, "stop", new UsageCost("USD", 0.0066m, "2026-10-10"));
        var session = new UsageSession(host.Engine.Display);
        decimal rate = host.Display.Rate;

        string money = UsageText.Money(0.0066m, "USD", host.Display);
        Assert.That(session.EndTurn([charged]), Does.EndWith($"· {money} · session {money}").And.Contain("· R"));
        Assert.That(await host.Engine.HandleUserCommandAsync("/usage", [charged]),
            Does.Contain($"- rate: {rate.ToString("0.####", CultureInfo.InvariantCulture)} ZAR/USD"));
    }

    /// <summary>A factory whose every model is the fake one, never asked here.</summary>
    private sealed class NoModelFactory : LouisAgent.Core.Llm.ILlmClientFactory
    {
        /// <summary>The fake model.</summary>
        public Microsoft.Extensions.AI.IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>The standard usage mapping.</summary>
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }

    /// <summary>
    /// Another dollar is written as its code, since "$0.10" in Australian dollars beside "$0.0021 charged" would read
    /// as US dollars; a distinct symbol stays.
    /// </summary>
    [TestCase("AUD", "$", "AUD")]
    [TestCase("CAD", "$", "CAD")]
    [TestCase("ZAR", "R", "R")]
    [TestCase("EUR", "€", "€")]
    [TestCase("USD", "$", "$")]
    public void DistinctSymbol_AnotherDollarIsWrittenAsItsCode(string code, string symbol, string expected)
    {
        Assert.That(DisplayCurrency.DistinctSymbol(code, symbol, "USD"), Is.EqualTo(expected));
    }

    /// <summary>The host's culture en-AU shows costs in Australian dollars, written by their code.</summary>
    [Test]
    public void HostCulture_EnAu_IsAudByCode()
    {
        var rates = ExchangeRates.Parse("""{ "as_of": "2026-10-09", "base": "USD", "rates": { "AUD": 1.4324 } }""",
            "test");

        var (display, _) = Resolve(new AgentOptions { HostCulture = "en-AU" }, rates: rates);

        Assert.That((display.Code, display.Symbol), Is.EqualTo(("AUD", "AUD")));
        Assert.That(UsageText.Money(0.07m, "USD", display), Is.EqualTo("0.1 AUD"));
    }

    /// <summary>The host's culture and the display currency are read.</summary>
    [Test]
    public void Settings_AreRead()
    {
        var options = BoundSettings.Agent(("HostCulture", "en-ZA"), ("DisplayCurrency", "EUR"));

        Assert.That((options.HostCulture, options.DisplayCurrency), Is.EqualTo(("en-ZA", "EUR")));
    }
}
