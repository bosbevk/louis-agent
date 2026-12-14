using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.Discovery;
using LouisAgent.Core.Llm.Caching;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Tests.Audit.Sinks;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// The host's parts on the builder, its model providers, its web, its telemetry, its tool discovery, its approval
/// policy, its audit sink and its audit stores, become the <see cref="HostServices"/> a host is built with, and none of each where none
/// was named.
/// </summary>
public class LouisAgentBuilderPartsTests
{
    /// <summary>With no part named, the services are core alone's: no web, no tracer, no discovery, no model.</summary>
    [Test]
    public void NoPartNamed_IsCoreAlonesServices()
    {
        var services = new LouisAgentBuilder().BuildServices();

        Assert.Multiple(() =>
        {
            Assert.That(services.Web, Is.Null);
            Assert.That(services.Telemetry, Is.Null);
            Assert.That(services.Discovery, Is.Null);
            Assert.That(services.Providers, Is.Empty);
            Assert.That(services.Audit, Is.Null);
            Assert.That(services.AuditStores, Is.Empty);
        });
    }

    /// <summary>Each part named is the one the services hold, and a provider named twice is held once.</summary>
    [Test]
    public void EachPartNamed_IsTheOneTheServicesHold()
    {
        var provider = new TestProvider();
        Func<AgentOptions, ReplayStore?, WebLimits, IWebAccess> web = (_, _, limits) => new NoWebAccess(limits);

        var opener = new AuditStoreOpener(AuditStoreKind.Mongo, (_, _) => new FakeAuditStore());

        var services = new LouisAgentBuilder()
            .Provider(provider).Provider(provider)
            .Web(web).Telemetry(NoTelemetry.Instance).Discovery(NoToolDiscovery.Instance)
            .Audit(InMemoryAuditSink.Shared).AuditStore(opener)
            .BuildServices();

        Assert.Multiple(() =>
        {
            Assert.That(services.Providers, Is.EqualTo(new ILlmProvider[] { provider }));
            Assert.That(services.Web, Is.SameAs(web));
            Assert.That(services.Telemetry, Is.SameAs(NoTelemetry.Instance));
            Assert.That(services.Discovery, Is.SameAs(NoToolDiscovery.Instance));
            Assert.That(services.Audit, Is.SameAs(InMemoryAuditSink.Shared));
            Assert.That(services.AuditStores, Is.EqualTo(new[] { opener }));
        });
    }

    /// <summary>
    /// A host's approval policy is the one the services hold; a host that names none asks before anything destructive.
    /// </summary>
    [Test]
    public void TheApprovalPolicy_IsTheHostsOrAskBeforeDestructive()
    {
        var ownPolicy = new RunEverything();

        var named = new LouisAgentBuilder().Approvals(ownPolicy).BuildServices();
        var unnamed = new LouisAgentBuilder().BuildServices();

        Assert.Multiple(() =>
        {
            Assert.That(named.ApprovalsOrDefault, Is.SameAs(ownPolicy));
            Assert.That(unnamed.ApprovalsOrDefault, Is.SameAs(AskBeforeDestructive.Instance));
        });
    }

    /// <summary>A host's own policy that lets every tool run.</summary>
    private sealed class RunEverything : IApprovalPolicy
    {
        /// <summary>Every tool runs.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => ToolApproval.Run;
    }

    /// <summary>A provider that hands out the fake model.</summary>
    private sealed class TestProvider : ILlmProvider
    {
        /// <summary>The provider's name.</summary>
        public string Name => "test";

        /// <summary>The fake model, whatever the profile.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>No prompt caching.</summary>
        public IPromptCachingStrategy CreatePromptCaching(LlmOptions options) => NoPromptCaching.Instance;
    }
}
