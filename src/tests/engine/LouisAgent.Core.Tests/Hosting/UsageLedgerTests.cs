using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Sinks;

namespace LouisAgent.Core.Tests.Hosting;

/// <summary>
/// The ledger a host opens hands back the running total a budget reads, seeded from the month already written, so a
/// restart doesn't forget what was spent.
/// </summary>
public class UsageLedgerTests
{
    private string _directory = null!;

    /// <summary>A logs folder of the test's own.</summary>
    [SetUp]
    public void SetUp() => _directory = Directory.CreateTempSubdirectory("usage-ledger-").FullName;

    /// <summary>Deletes the test's folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    /// <summary>A priced line of this month's ledger, at the time given.</summary>
    private static string PricedLine(DateTimeOffset at, string session, decimal usd) =>
        $$$"""{"at":"{{{at:O}}}","round":1,"purpose":"turn","host":"api","session":"{{{session}}}","turn":1,"task":null,"run":null,"service":null,"model":"claude-haiku-5-5","tokens":{"input":10,"cache_write":null,"cache_read":null,"output":5,"reasoning":null},"duration_ms":1,"stop":"stop","cost":{"currency":"USD","amount":{{{usd.ToString(System.Globalization.CultureInfo.InvariantCulture)}}},"price_table":"2026-11-01"}}""";

    /// <summary>A ledger in the test's folder, with no price table.</summary>
    private AgentOptions Options() => new()
    {
        LogDirectory = _directory,
        PricesFile = Path.Combine(_directory, "no-prices.json")
    };

    /// <summary>
    /// The month already in the ledger is counted at start-up; a line that isn't a record, as a crash mid-write
    /// leaves, is skipped and the rest still counted.
    /// </summary>
    [Test]
    public void Open_CountsTheMonthAlreadyWritten_SkippingALineItCantRead()
    {
        var now = DateTimeOffset.UtcNow;
        string month = Path.Combine(_directory, JsonlUsageSink.FileNameFor(now));
        File.WriteAllLines(month, [PricedLine(now, "s1", 0.25m), PricedLine(now, "s1", 0.50m), """{"at":"20"""]);

        var ledger = (SpendTally)UsageLedger.Open(Options(), new HostLimits())!;

        Assert.That(ledger.Spent(SpendKey.OfSession("s1")), Is.EqualTo(0.75m));
    }
}
