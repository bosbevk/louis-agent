using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Llm.ToolSearch;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Web;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting.Engines;

/// <summary>
/// Where a profile's engine starts: the instance's defaults whole on its own model; on a session's own model, the
/// five parts a model brings come from it and the other three stay the instance's, the host's objects carried by
/// reference, never copied, and the defaults left as they were.
/// </summary>
public class ProfileEngineBuilderTests
{
    /// <summary>The instance's defaults, each part set to an object a test can find again.</summary>
    private static readonly AgentEngineParts Defaults = new(new EngineLimits())
    {
        SupportsTools = true,
        UsageSink = new ListUsageSink(),
        UsageMapper = new StandardUsageMapper(),
        Display = DisplayCurrency.Charged("USD"),
        Thinking = ReasoningEffort.Medium,
        StaleThinking = StripStaleThinking.Instance,
        ToolSearch = NoToolSearch.Instance,
        Approvals = AskBeforeDestructive.Instance
    };

    /// <summary>A builder over the repo's settings and those defaults.</summary>
    private static ProfileEngineBuilder Builder()
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = TestPaths.RepoRoot,
            SkillsDirectory = TestPaths.Skills,
            RatesUrl = null
        };
        var parts = new AgentEngineFactoryParts(new FakeChatClient(), options, Defaults);
        var limits = new EngineLimits();
        var context = new ToolsetContext(options, new NoWebAccess(limits.Web), limits);
        return new ProfileEngineBuilder(parts, context);
    }

    /// <summary>On the instance's own model, an engine starts from the defaults whole.</summary>
    [Test]
    public void OnTheInstancesModel_AnEngineStartsFromTheDefaultsWhole()
    {
        var parts = Builder().PartsFor(model: null);

        Assert.That(parts, Is.EqualTo(Defaults));
    }

    /// <summary>
    /// On a session's own model, its tool support, usage mapping and thinking come from it and the instance's
    /// stale-thinking and tool-search strategies are dropped; the ledger, the display and the policy stay the
    /// instance's.
    /// </summary>
    [Test]
    public void OnASessionsModel_FivePartsComeFromIt_AndThreeStayTheInstances()
    {
        var mapper = new StandardUsageMapper();
        var local = new SessionLlm("local", new FakeChatClient(), SupportsTools: false, UsageMapper: mapper,
            Thinking: ReasoningEffort.Low);

        var parts = Builder().PartsFor(local);

        Assert.Multiple(() =>
        {
            Assert.That(parts.SupportsTools, Is.False);
            Assert.That(parts.UsageMapper, Is.SameAs(mapper));
            Assert.That(parts.Thinking, Is.EqualTo(ReasoningEffort.Low));
            Assert.That(parts.StaleThinking, Is.Null);
            Assert.That(parts.ToolSearch, Is.Null);
            Assert.That(parts.UsageSink, Is.SameAs(Defaults.UsageSink));
            Assert.That(parts.Display, Is.EqualTo(Defaults.Display));
            Assert.That(parts.Approvals, Is.SameAs(Defaults.Approvals));
        });
    }

    /// <summary>
    /// A session on a model that refuses to be made to call a tool is asked its own way, even on an instance whose
    /// model takes it.
    /// </summary>
    [Test]
    public void OnASessionsModel_TheOwedToolIsAskedForItsWay()
    {
        var opus = new SessionLlm("opus", new FakeChatClient(), OwedToolChoice: AutoToolChoice.Instance);

        var parts = Builder().PartsFor(opus);

        Assert.That(parts.OwedToolChoice, Is.SameAs(AutoToolChoice.Instance));
    }

    /// <summary>A profile's copy carries the host's objects by reference, and leaves the defaults alone.</summary>
    [Test]
    public void AProfilesCopy_CarriesTheHostsObjects_AndLeavesTheDefaultsAlone()
    {
        var local = new SessionLlm("local", new FakeChatClient(), Thinking: ReasoningEffort.Low);

        var parts = Builder().PartsFor(local);

        Assert.Multiple(() =>
        {
            Assert.That(parts, Is.Not.SameAs(Defaults), "a copy, not the defaults themselves");
            Assert.That(parts.UsageSink, Is.SameAs(Defaults.UsageSink), "the ledger itself, not a copy of it");
            Assert.That(Defaults.Thinking, Is.EqualTo(ReasoningEffort.Medium), "the defaults are unchanged");
        });
    }
}
