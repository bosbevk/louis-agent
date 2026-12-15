using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Audit.Mongo.Tests.Config;

/// <summary>
/// With <c>Agent:AuditStore</c> at <c>mongo</c>, the host stops at start for an address that is missing or unreadable,
/// a lease outside what a writer may hold, and a retention to apply, each naming its key and never the address's user
/// or password; with the store at <c>file</c> the section is not asked about.
/// </summary>
public class MongoAuditChecksTests
{
    /// <summary>A secret the address holds, which no refusal may repeat.</summary>
    private const string Secret = "s3cretpassword";

    /// <summary>An address the driver reads, with a user and a password.</summary>
    private const string ReadableUrl = $"mongodb://auditor:{Secret}@db.example:27017/audit";

    /// <summary>An address the driver can't read, holding the same user and password.</summary>
    private const string UnreadableUrl = $"mongodb://auditor:{Secret}@db.example:notaport/audit";

    /// <summary>The settings a mongo host starts on, which each case changes one of.</summary>
    private static readonly (string Key, string Value)[] Mongo =
    [
        ("Agent:AuditStore", "mongo"),
        ("AuditMongo:Url", ReadableUrl),
    ];

    /// <summary>A missing address stops the start, naming its key.</summary>
    [Test]
    public void Mongo_WithNoUrl_StopsTheStart_NamingTheKey() =>
        Assert.That(() => Bound(("Agent:AuditStore", "mongo")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("AuditMongo:Url isn't set"));

    /// <summary>A blank address is a missing one.</summary>
    [Test]
    public void Mongo_WithABlankUrl_StopsTheStart_NamingTheKey() =>
        Assert.That(() => Bound(("Agent:AuditStore", "mongo"), ("AuditMongo:Url", "  ")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("AuditMongo:Url isn't set"));

    /// <summary>
    /// An address the driver can't read stops the start, naming its key and never its user or password: a port that
    /// isn't one, a password's slash unescaped, and a write concern the driver refuses.
    /// </summary>
    [TestCase(UnreadableUrl)]
    [TestCase($"mongodb://auditor:{Secret}/x@db.example:27017/audit")]
    [TestCase($"mongodb://auditor:{Secret}@db.example:27017/audit?w=-1")]
    public void Mongo_WithAnUnreadableUrl_StopsTheStart_NamingTheKey_ButNotTheUserOrPassword(string url)
    {
        var refused = Assert.Throws<OptionsValidationException>(() =>
            Bound(("Agent:AuditStore", "mongo"), ("AuditMongo:Url", url)))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("AuditMongo:Url isn't an address"));
            Assert.That(refused.Message, Does.Not.Contain(Secret).And.Not.Contain("auditor"));
        });
    }

    /// <summary>A lease shorter or longer than a writer may hold stops the start, naming its key.</summary>
    [TestCase("00:00:04")]
    [TestCase("00:10:01")]
    [TestCase("00:00:00")]
    public void Mongo_WithALeaseOutsideTheRange_StopsTheStart_NamingTheKey(string lease) =>
        Assert.That(() => Bound([.. Mongo, ("AuditMongo:WriterLease", lease)]),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("AuditMongo:WriterLease is"));

    /// <summary>The shortest and the longest lease are allowed.</summary>
    [TestCase("00:00:05")]
    [TestCase("00:10:00")]
    public void Mongo_WithALeaseAtTheEdgeOfTheRange_Starts(string lease) =>
        Assert.That(Bound([.. Mongo, ("AuditMongo:WriterLease", lease)]).WriterLease, Is.EqualTo(TimeSpan.Parse(lease)));

    /// <summary>A retention to apply stops the start, naming both settings.</summary>
    [Test]
    public void Mongo_WithARetention_StopsTheStart_NamingBothSettings() =>
        Assert.That(() => Bound([.. Mongo, ("Limits:Host:AuditRetentionMonths", "6")]),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Limits:Host:AuditRetentionMonths is 6")
                .And.Message.Contains("Agent:AuditStore is mongo"));

    /// <summary>No retention, a readable address and a lease in range start, and the settings are as the section sets them.</summary>
    [Test]
    public void Mongo_WithEverythingRight_Starts_OnTheSettingsTheSectionSets()
    {
        MongoAuditOptions options = Bound([.. Mongo, ("AuditMongo:WriterLease", "00:01:00")]);

        Assert.Multiple(() =>
        {
            Assert.That(options.Url, Is.EqualTo(ReadableUrl));
            Assert.That(options.WriterLease, Is.EqualTo(TimeSpan.FromMinutes(1)));
        });
    }

    /// <summary>With the store at <c>file</c>, none of the section's settings is asked about.</summary>
    [Test]
    public void File_AsksNothingOfTheSection() =>
        Assert.That(() => Bound(("Agent:AuditStore", "file"), ("AuditMongo:Url", UnreadableUrl),
                ("AuditMongo:WriterLease", "00:00:01"), ("Limits:Host:AuditRetentionMonths", "6")),
            Throws.Nothing);

    /// <summary>
    /// The store's settings as the host's services hold them, over a configuration of these keys, with core's settings
    /// bound as every host binds them.
    /// </summary>
    private static MongoAuditOptions Bound(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create<string, string?>(s.Key, s.Value)))
            .Build();
        var agent = new LouisAgentBuilder(new ServiceCollection(), configuration);
        agent.Services.AddSingleton<IConfiguration>(configuration);
        CoreSettingsBinding.Add(agent.Services);
        agent.MongoAudit();
        using var provider = agent.Services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<MongoAuditOptions>>().Value;
    }
}
