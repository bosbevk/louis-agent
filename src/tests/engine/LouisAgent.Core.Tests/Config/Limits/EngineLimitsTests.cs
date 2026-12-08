using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Tests.Config.Settings;
using LouisAgent.Core.Web;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Tests.Config.Limits;

/// <summary>
/// The limits a host may tune, the <c>Limits</c> section: today's values when none are given, a value given read
/// from its part's section, zero and negatives stopping the start with the key named, and the limits reaching the
/// host's engine.
/// </summary>
[NonParallelizable]
public class EngineLimitsTests
{
    /// <summary>Puts the logging back after each test, since a host configures it for the whole process.</summary>
    [TearDown]
    public void TearDown() => AgentLogging.Configure(null);

    /// <summary>With nothing given, every limit is today's value.</summary>
    [Test]
    public void NoneGiven_IsTodaysValues()
    {
        var limits = BoundSettings.Limits();

        Assert.Multiple(() =>
        {
            Assert.That((limits.Turns.ToolRounds, limits.Turns.OutputTokens, limits.Turns.CutOffContinuations,
                    limits.Turns.ToolResultCharacters, limits.Turns.SummaryInputCharacters),
                Is.EqualTo((10, 16_000, 3, 50_000, 200_000)));
            Assert.That((limits.Delegation.MaxDepth, limits.Delegation.SubSessionPromptBudget,
                    limits.Delegation.AsksPerTurn, limits.Delegation.LookupsPerTurn,
                    limits.Delegation.OpenSubSessions),
                Is.EqualTo((4, 80_000, 3, 16, 3)));
            Assert.That((limits.Delegation.LookupTimeout, limits.Delegation.PeerTimeout,
                    limits.Delegation.PeerWorkTimeout),
                Is.EqualTo((TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(10))));
            Assert.That((limits.Host.SkillScriptTimeout, limits.Host.Engines, limits.Host.ShutdownTimeout,
                    limits.Host.PricesUrlTimeout, limits.Host.RatesUrlTimeout, limits.Host.AuditLockTimeout,
                    limits.Host.TelemetryFlushWait),
                Is.EqualTo((TimeSpan.FromSeconds(60), 16, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(3))));
            Assert.That((limits.Web.PageBytes, limits.Web.Redirects, limits.Web.BrowserPages,
                    limits.Web.PageLoadTimeout, limits.Web.PageSettleTimeout, limits.Web.FetchTimeout),
                Is.EqualTo((5L * 1024 * 1024, 5, 4, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(20))));
        });
    }

    /// <summary>A value given is read from its part's own section.</summary>
    [Test]
    public void AValueGiven_IsReadFromItsPartsSection()
    {
        var limits = BoundSettings.Limits(("Turns:ToolRounds", "7"), ("Delegation:LookupTimeout", "00:00:30"),
            ("Host:Engines", "8"), ("Web:PageBytes", "1048576"), ("Web:FetchTimeout", "00:00:45"));

        Assert.That((limits.Turns.ToolRounds, limits.Delegation.LookupTimeout, limits.Host.Engines,
                limits.Web.PageBytes, limits.Web.FetchTimeout),
            Is.EqualTo((7, TimeSpan.FromSeconds(30), 8, 1_048_576L, TimeSpan.FromSeconds(45))));
    }

    /// <summary>A limit of zero, or below, stops the start and names the limit.</summary>
    [TestCase("Turns:ToolRounds", "0", "ToolRounds")]
    [TestCase("Delegation:AsksPerTurn", "-1", "AsksPerTurn")]
    [TestCase("Delegation:SequenceStepInputCharacters", "0", "SequenceStepInputCharacters")]
    [TestCase("Host:SkillScriptTimeout", "00:00:00", "SkillScriptTimeout")]
    [TestCase("Web:PageBytes", "0", "PageBytes")]
    [TestCase("Web:FetchTimeout", "00:00:00", "FetchTimeout")]
    public void AZeroOrBelow_StopsTheStart_NamingTheLimit(string key, string value, string named)
    {
        var error = Assert.Throws<OptionsValidationException>(() => BoundSettings.Limits((key, value)))!;

        Assert.That(error.Message, Does.Contain(named));
    }

    /// <summary>A readable value in the audit record holds 256 characters unless the host gives fewer.</summary>
    [Test]
    public void TheAuditsReadableCharacters_Are256_AndAHostMayGiveFewer() =>
        Assert.That((BoundSettings.Limits().Host.AuditReadableCharacters,
                BoundSettings.Limits(("Host:AuditReadableCharacters", "1")).Host.AuditReadableCharacters,
                BoundSettings.Limits(("Host:AuditReadableCharacters", "256")).Host.AuditReadableCharacters),
            Is.EqualTo((256, 1, 256)));

    /// <summary>None at all, or more than 256, stops the start and names the limit.</summary>
    [TestCase("0")]
    [TestCase("257")]
    public void TheAuditsReadableCharacters_OutsideOneTo256_StopTheStart(string value)
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Limits(("Host:AuditReadableCharacters", value)))!;

        Assert.That(error.Message, Does.Contain("AuditReadableCharacters"));
    }

    /// <summary>A depth below zero, or text, stops the host at start.</summary>
    [TestCase("-1")]
    [TestCase("four")]
    public void ADepthThatCantBeRight_StopsTheStart(string value) =>
        Assert.That(() => BoundSettings.Limits(("Delegation:MaxDepth", value)), Throws.InstanceOf<Exception>());

    /// <summary>A sequence step's input holds 50,000 characters unless the host says otherwise.</summary>
    [Test]
    public void ASequenceStepsInput_IsReadFromSettings_FiftyThousandByDefault() =>
        Assert.That((new DelegationLimits().SequenceStepInputCharacters,
                BoundSettings.Limits(("Delegation:SequenceStepInputCharacters", "20000")).Delegation
                    .SequenceStepInputCharacters),
            Is.EqualTo((50_000, 20_000)));

    /// <summary>The sub-session budget's 0 is its way of being off, so it is taken.</summary>
    [Test]
    public void TheSubSessionBudgetsZero_TurnsItOff() =>
        Assert.That(BoundSettings.Limits(("Delegation:SubSessionPromptBudget", "0")).Delegation
            .SubSessionPromptBudget, Is.Zero);

    /// <summary>The limits the host was given are the ones its engine keeps to.</summary>
    [Test]
    public void TheHostsLimits_ReachItsEngine()
    {
        var limits = BoundSettings.Limits(("Turns:ToolRounds", "7"));
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), limits);

        var host = AgentHost.Build(settings, new NoModelFactory(), services: InMemoryAuditSink.Services);

        Assert.That(host.Engine.Limits.Turns.ToolRounds, Is.EqualTo(7));
    }

    /// <summary>The host keeps no more engines built than its limit, the least used dropped first.</summary>
    [Test]
    public void TheHostsEnginesLimit_IsHowManyItKeeps()
    {
        var limits = BoundSettings.Limits(("Host:Engines", "1"));
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), limits);
        var host = AgentHost.Build(settings, new NoModelFactory(), services: InMemoryAuditSink.Services);

        host.Engines.GetOrCreate([]);

        Assert.That(host.Engines.Profiles, Has.Count.EqualTo(1));
    }

    /// <summary>The host builds its web with its own web limits, read from the settings.</summary>
    [Test]
    public void TheHostsWebLimits_AreTheOnesItsWebIsBuiltWith()
    {
        var limits = BoundSettings.Limits(("Web:Redirects", "1"));
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), limits);
        int? redirects = null;
        var services = new HostServices(Web: (_, _, web) =>
            {
                redirects = web.Redirects;
                return new NoWebAccess(web);
            },
            Audit: InMemoryAuditSink.Shared);

        AgentHost.Build(settings, new NoModelFactory(), services: services);

        Assert.That(redirects, Is.EqualTo(1));
    }

    /// <summary>A client factory that hands back a fake model, so no host here calls one.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model, whatever is asked for.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>The standard mapper, since nothing is recorded.</summary>
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }
}
