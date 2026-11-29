using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.Discovery;
using LouisAgent.Core.Llm.Caching;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// F140.1, step 3: the host's parts on the builder, its model providers, its web, its telemetry and its tool
/// discovery, become the <see cref="HostServices"/> a host is built with, and none of each where none was named.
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
        });
    }

    /// <summary>Each part named is the one the services hold, and a provider named twice is held once.</summary>
    [Test]
    public void EachPartNamed_IsTheOneTheServicesHold()
    {
        var provider = new TestProvider();
        Func<AgentOptions, ReplayStore?, IWebAccess> web = (_, _) => NoWebAccess.Instance;

        var services = new LouisAgentBuilder()
            .Provider(provider).Provider(provider)
            .Web(web).Telemetry(NoTelemetry.Instance).Discovery(NoToolDiscovery.Instance)
            .BuildServices();

        Assert.Multiple(() =>
        {
            Assert.That(services.Providers, Is.EqualTo(new ILlmProvider[] { provider }));
            Assert.That(services.Web, Is.SameAs(web));
            Assert.That(services.Telemetry, Is.SameAs(NoTelemetry.Instance));
            Assert.That(services.Discovery, Is.SameAs(NoToolDiscovery.Instance));
        });
    }

    /// <summary>A provider that hands out the fake model.</summary>
    private sealed class TestProvider : ILlmProvider
    {
        public string Name => "test";

        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        public IPromptCachingStrategy CreatePromptCaching(LlmOptions options) => NoPromptCaching.Instance;
    }
}
