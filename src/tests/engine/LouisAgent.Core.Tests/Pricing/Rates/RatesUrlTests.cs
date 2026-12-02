using System.Net;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Pricing.Rates;

/// <summary>
/// The rates' address (Frankfurter by default, or another louis-agent's GET /v1/rates), read by the rates' format,
/// falling back to the rates' file when it can't be used; as the prices' address and file are.
/// </summary>
public class RatesUrlTests
{
    /// <summary>Frankfurter's answer: dollars to rands.</summary>
    private const string FrankfurterReply =
        """{"amount":1.0,"base":"USD","date":"2026-10-11","rates":{"ZAR":16.6}}""";

    /// <summary>The rates file, in our own format, marked as the file's.</summary>
    private const string FileRates = """
                                     { "as_of": "2026-10-09", "base": "USD", "source": "file",
                                       "rates": { "ZAR": 16.5331 } }
                                     """;

    private string _dir = null!;
    private string _file = null!;

    /// <summary>A folder of the test's own, holding the rates file.</summary>
    [SetUp]
    public void SetUp()
    {
        _dir = Directory.CreateTempSubdirectory("rates-url-").FullName;
        _file = Path.Combine(_dir, "rates.json");
        File.WriteAllText(_file, FileRates);
    }

    /// <summary>Deletes the test's folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_dir, recursive: true);

    /// <summary>Core's settings with the rates' address and format given, and this test's rates file.</summary>
    private AgentOptions Options(string? url, RatesFormat format = RatesFormat.Frankfurter) => new()
    {
        RatesUrl = url,
        RatesFormat = format,
        RatesFile = _file
    };

    /// <summary>An address that answers every request with this status and body.</summary>
    private static StubHandler Answer(HttpStatusCode status, string body) =>
        new(_ => new HttpResponseMessage(status) { Content = new StringContent(body) });

    /// <summary>
    /// The rates these settings load, from the address the handler answers, on the host's limits (today's when none
    /// are given), and what was logged on stderr.
    /// </summary>
    private static (ExchangeRates Rates, string Stderr) Load(AgentOptions options, HttpMessageHandler? handler = null,
        HostLimits? limits = null)
    {
        var stderr = new StringWriter();
        var original = Console.Error;
        Console.SetError(stderr);
        try
        {
            return (ExchangeRatesLoader.Load(options, "USD", limits ?? new HostLimits(), handler), stderr.ToString());
        }
        finally
        {
            Console.SetError(original);
        }
    }

    /// <summary>When Frankfurter answers, its rates are used and the log says where they came from.</summary>
    [Test]
    public void LoadRates_FrankfurterAnswers_UsesItsRates()
    {
        var handler = Answer(HttpStatusCode.OK, FrankfurterReply);

        var (rates, stderr) = Load(Options(AgentOptions.DefaultRatesUrl), handler);

        Assert.That(handler.Requests.Single().Url, Is.EqualTo(AgentOptions.DefaultRatesUrl));
        Assert.That((rates.AsOf, rates.RateFor("ZAR")), Is.EqualTo(("2026-10-11", (decimal?)16.6m)));
        Assert.That(stderr, Does.Contain("[INFO] Rates: https://api.frankfurter.dev"));
    }

    /// <summary>
    /// Another louis-agent's rates are read as ours, as the demo's orchestrator reads demo-api's GET /v1/rates.
    /// </summary>
    [Test]
    public void LoadRates_AnotherLouisAgentsRates_ReadAsOurs()
    {
        var handler = Answer(HttpStatusCode.OK, FileRates.Replace("\"file\"", "\"api\""));

        var (rates, _) = Load(Options("http://demo-api:8080/rates", RatesFormat.RatesJson), handler);

        Assert.That(rates.Source, Is.EqualTo("api"));
    }

    /// <summary>A server slower than the host's wait is given up on at that wait, and the file is used.</summary>
    [Test]
    public void LoadRates_SlowerThanTheHostsWait_FallsBackToTheFile_AtThatWait()
    {
        var limits = new HostLimits { RatesUrlTimeout = TimeSpan.FromMilliseconds(200) };
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var (rates, _) = Load(Options(AgentOptions.DefaultRatesUrl), new SlowServer(), limits);

        Assert.That(rates.Source, Is.EqualTo("file"));
        Assert.That(clock.Elapsed, Is.LessThan(TimeSpan.FromSeconds(3)), "the host's wait, not today's five seconds");
    }

    /// <summary>A server that can't be reached is said in the log, and the file is used.</summary>
    [Test]
    public void LoadRates_Unreachable_FallsBackToTheFile()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("No such host is known."));

        var (rates, stderr) = Load(Options(AgentOptions.DefaultRatesUrl), handler);

        Assert.That(rates.Source, Is.EqualTo("file"));
        Assert.That(stderr, Does.Contain("[WARN] Rates:").And.Contain("using the rates file instead"));
    }

    /// <summary>
    /// An error, or a reply it can't map, falls back to the file with a warning: a third party's reply changing shape,
    /// or failing, never stops an agent.
    /// </summary>
    [TestCase(HttpStatusCode.InternalServerError, "{}")]
    [TestCase(HttpStatusCode.OK, "<html>maintenance</html>")]
    [TestCase(HttpStatusCode.OK, """{"error":"not found"}""")]
    public void LoadRates_ErrorOrAReplyItCantMap_FallsBackToTheFile(HttpStatusCode status, string body)
    {
        var (rates, stderr) = Load(Options(AgentOptions.DefaultRatesUrl), Answer(status, body));

        Assert.That(rates.Source, Is.EqualTo("file"));
        Assert.That(stderr, Does.Contain("[WARN] Rates:"));
    }

    /// <summary>With the address off, the file is read and nothing is asked.</summary>
    [Test]
    public void LoadRates_Off_ReadsTheFileWithoutAsking()
    {
        var handler = Answer(HttpStatusCode.OK, FrankfurterReply);

        var (rates, _) = Load(Options(url: null), handler);

        Assert.That(handler.Requests, Is.Empty);
        Assert.That(rates.Source, Is.EqualTo("file"));
    }

    /// <summary>
    /// An address that answers in another currency is the provider's change, not the operator's mistake, as
    /// Frankfurter v2 reading ?from= as a date answers in euros: it warns and uses the file, never converting with the
    /// wrong rates nor stopping every host from starting.
    /// </summary>
    [Test]
    public void LoadRates_UrlAnswersInAnotherCurrency_FallsBackToTheFile()
    {
        const string fromEur = """{"amount":1.0,"base":"EUR","date":"2026-10-09","rates":{"ZAR":18.53}}""";

        var (rates, stderr) = Load(Options(AgentOptions.DefaultRatesUrl), Answer(HttpStatusCode.OK, fromEur));

        Assert.That((rates.Source, rates.Base), Is.EqualTo(("file", "USD")));
        Assert.That(stderr,
            Does.Contain("[WARN] Rates:").And.Contain("are from EUR").And.Contain("using the rates file instead"));
    }

    /// <summary>The default address uses Frankfurter v1's documented base parameter.</summary>
    [Test]
    public void DefaultRatesUrl_UsesV1sDocumentedBaseParameter()
    {
        Assert.That(AgentOptions.DefaultRatesUrl, Is.EqualTo("https://api.frankfurter.dev/v1/latest?base=USD"));
    }

    /// <summary>A rates file from another currency is our own mistake, and stops start-up.</summary>
    [Test]
    public void LoadRates_FileFromAnotherCurrency_StopsStartUp()
    {
        File.WriteAllText(_file, FileRates.Replace("\"USD\"", "\"EUR\""));

        Assert.That(() => Load(Options(url: null)), Throws.TypeOf<WrongBaseException>());
    }

    /// <summary>A rates file that can't be read stops start-up, naming the file.</summary>
    [Test]
    public void LoadRates_MalformedFile_StopsStartUpNamingIt()
    {
        File.WriteAllText(_file, "{ not json");

        Assert.That(() => Load(Options(url: null)), Throws.TypeOf<InvalidDataException>().With.Message.Contain(_file));
    }

    /// <summary>With no file, there are no rates, and the warning says costs show in the table's currency.</summary>
    [Test]
    public void LoadRates_NoFile_IsEmptyWithAWarning()
    {
        File.Delete(_file);

        var (rates, stderr) = Load(Options(url: null));

        Assert.That(rates.IsEmpty, Is.True);
        Assert.That(stderr, Does.Contain("[WARN] No exchange rates").And.Contain("shown in USD"));
    }

    /// <summary>An address that isn't http or https stops start-up, naming the setting.</summary>
    [Test]
    public void LoadRates_NotAnHttpUrl_Throws()
    {
        Assert.That(() => Load(Options("file:///etc/passwd")),
            Throws.TypeOf<InvalidDataException>().With.Message.Contain("Agent:RatesUrl"));
    }

    /// <summary>None given is Frankfurter; empty turns the fetch off; an address given is used.</summary>
    [TestCase(null, AgentOptions.DefaultRatesUrl)]
    [TestCase("", null)]
    [TestCase("http://demo-api:8080/rates", "http://demo-api:8080/rates")]
    public void RatesUrlSetting_DefaultsToFrankfurter_EmptyTurnsItOff(string? value, string? expected) =>
        Assert.That(BoundSettings.Agent(("RatesUrl", value)).RatesUrl, Is.EqualTo(expected));

    /// <summary>The rates' format and their file are read.</summary>
    [Test]
    public void RatesFormatAndFileSettings_AreRead()
    {
        var options = BoundSettings.Agent(("RatesFormat", "rates-json"), ("RatesFile", "/config/rates.json"));

        Assert.That((options.RatesFormat, options.RatesFile),
            Is.EqualTo((RatesFormat.RatesJson, "/config/rates.json")));
    }
}
