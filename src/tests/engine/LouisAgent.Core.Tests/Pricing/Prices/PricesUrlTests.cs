using LouisAgent.Core.Pricing.Prices;
using System.Net;
using System.Text.Json;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Pricing.Prices;

/// <summary>
/// The prices' address: the price table over HTTP (e.g. LouisAgent.Api's GET /v1/prices), falling back to the file
/// when it can't be reached.
/// </summary>
public class PricesUrlTests
{
    /// <summary>The table the address answers with, a day newer than the file's.</summary>
    private const string UrlTable = """
                                    { "as_of": "2026-10-11", "currency": "USD",
                                      "models": { "claude-haiku-5-5": {
                                        "input": 0.10, "output": 0.50, "cache_read": 0.01,
                                        "cache_write_5m": 0.125, "cache_write_1h": 0.20 } } }
                                    """;

    /// <summary>The table in the prices file.</summary>
    private const string FileTable = """
                                     { "as_of": "2026-10-10", "currency": "USD",
                                       "models": { "claude-haiku-5-5": {
                                         "input": 0.10, "output": 0.50, "cache_read": 0.01,
                                         "cache_write_5m": 0.125, "cache_write_1h": 0.20 } } }
                                     """;

    private string _dir = null!;
    private string _file = null!;

    /// <summary>A folder of the test's own, holding the prices file.</summary>
    [SetUp]
    public void SetUp()
    {
        _dir = Directory.CreateTempSubdirectory("prices-url-").FullName;
        _file = Path.Combine(_dir, "prices.json");
        File.WriteAllText(_file, FileTable);
    }

    /// <summary>Deletes the test's folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_dir, recursive: true);

    /// <summary>Core's settings with the prices' address given, and this test's prices file.</summary>
    private AgentOptions Options(string url) => new()
    {
        PricesUrl = url,
        PricesFile = _file
    };

    /// <summary>
    /// The table these settings load, from the address the handler answers, on the host's limits (today's when none
    /// are given), and what was logged on stderr.
    /// </summary>
    private static (PriceTable Prices, string Stderr) Load(AgentOptions options, HttpMessageHandler handler,
        HostLimits? limits = null)
    {
        var stderr = new StringWriter();
        var original = Console.Error;
        Console.SetError(stderr);
        try
        {
            return (PriceTableLoader.Load(options, limits ?? new HostLimits(), handler), stderr.ToString());
        }
        finally
        {
            Console.SetError(original);
        }
    }

    /// <summary>When the address answers, its table is used, not the file's.</summary>
    [Test]
    public void LoadPrices_UrlAnswers_UsesItsTable()
    {
        Uri? asked = null;
        var handler = new StubHandler(request =>
        {
            asked = request.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(UrlTable) };
        });

        var (prices, _) = Load(Options("http://demo-api:8080/prices"), handler);

        Assert.That(asked, Is.EqualTo(new Uri("http://demo-api:8080/prices")));
        Assert.That(prices.AsOf, Is.EqualTo("2026-10-11"), "the URL's table, not the file's");
    }

    /// <summary>
    /// An error from the address, as the API's 404 when it has no table of its own, falls back to the file with a
    /// warning.
    /// </summary>
    [Test]
    public void LoadPrices_UrlAnswersWithAnError_FallsBackToTheFile()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var (prices, stderr) = Load(Options("http://demo-api:8080/prices"), handler);

        Assert.That(prices.AsOf, Is.EqualTo("2026-10-10"));
        Assert.That(stderr, Does.Contain("[WARN] Prices: http://demo-api:8080/prices can't be reached"));
    }

    /// <summary>A server slower than the host's wait is given up on at that wait, and the file is used.</summary>
    [Test]
    public void LoadPrices_SlowerThanTheHostsWait_FallsBackToTheFile_AtThatWait()
    {
        var limits = new HostLimits { PricesUrlTimeout = TimeSpan.FromMilliseconds(200) };
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var (prices, _) = Load(Options("http://demo-api:8080/prices"), new SlowServer(), limits);

        Assert.That(prices.AsOf, Is.EqualTo("2026-10-10"));
        Assert.That(clock.Elapsed, Is.LessThan(TimeSpan.FromSeconds(3)), "the host's wait, not today's ten seconds");
    }

    /// <summary>A server that can't be reached is said in the log, and the file is used.</summary>
    [Test]
    public void LoadPrices_UrlUnreachable_FallsBackToTheFile()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("Connection refused"));

        var (prices, stderr) = Load(Options("http://demo-api:8080/prices"), handler);

        Assert.That(prices.AsOf, Is.EqualTo("2026-10-10"));
        Assert.That(stderr, Does.Contain("Connection refused"));
    }

    /// <summary>
    /// An address reached that answers something that isn't a table stops start-up, as a malformed file does.
    /// </summary>
    [Test]
    public void LoadPrices_UrlAnswersSomethingThatIsNotATable_Throws()
    {
        var handler = new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>") });

        var ex = Assert.Throws<InvalidDataException>(() =>
            PriceTableLoader.Load(Options("http://demo-api:8080/prices"), new HostLimits(), handler));
        Assert.That(ex!.Message, Does.Contain("http://demo-api:8080/prices"));
    }

    /// <summary>An address that isn't an absolute http one stops start-up.</summary>
    [TestCase("demo-api:8080/prices")]
    [TestCase("file:///etc/prices.json")]
    public void LoadPrices_NotAnHttpUrl_Throws(string url) =>
        Assert.Throws<InvalidDataException>(() =>
            PriceTableLoader.Load(Options(url), new HostLimits(),
                new StubHandler(_ => throw new InvalidOperationException())));

    /// <summary>The prices' address is read.</summary>
    [Test]
    public void PricesUrlSetting_IsRead() =>
        Assert.That(BoundSettings.Agent(("PricesUrl", "http://demo-api:8080/prices")).PricesUrl,
            Is.EqualTo("http://demo-api:8080/prices"));

    /// <summary>
    /// The table written as JSON, as GET /v1/prices serves it, reads back as exactly the same prices in another host.
    /// </summary>
    [Test]
    public void PriceTable_WrittenAsJson_ReadsBackTheSame()
    {
        PriceTable shipped =
            PriceTable.Load(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/config", "prices.json"));

        PriceTable copy = PriceTable.Parse(JsonSerializer.Serialize(shipped, PriceTable.Json), "GET /v1/prices");

        Assert.That(copy.AsOf, Is.EqualTo(shipped.AsOf));
        Assert.That(copy.Models.Keys, Is.EquivalentTo(shipped.Models.Keys));
        Assert.That(copy.Find("claude-haiku-5-5")!.LongPrompt!.Output,
            Is.EqualTo(shipped.Find("claude-haiku-5-5")!.LongPrompt!.Output));
        Assert.That(copy.Find("claude-opus-5-5")!.CacheWrite1h,
            Is.EqualTo(shipped.Find("claude-opus-5-5")!.CacheWrite1h));
    }
}
