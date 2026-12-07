using LouisAgent.Acp.Rider;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Prompting.Providers;

namespace LouisAgent.Acp.Tests.Rider;

/// <summary>
/// Rider's discovery, which lives in the ACP host and not in core: it gives up quietly when Rider isn't there,
/// finishes rather than hangs, and stays off when the setting says so.
/// </summary>
public class RiderToolDiscoveryTests
{
    /// <summary>An engine whose model takes tools, on a model that is never asked.</summary>
    private static AgentEngine Engine() =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(),
                new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory }, new EngineLimits())
            .WithSupportsTools(true).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>A discovery pointed at a port nothing listens on.</summary>
    private static RiderToolDiscovery Unreachable() =>
        new(new RiderOptions { Endpoint = "http://localhost:99999" });

    /// <summary>With Rider not there, discovery doesn't throw.</summary>
    [Test]
    public void WhenRiderIsUnavailable_ItDoesNotThrow() =>
        Assert.DoesNotThrowAsync(() => Unreachable().DiscoverAndRegisterAsync(Engine()));

    /// <summary>With Rider not there, discovery finishes within five seconds.</summary>
    [Test]
    public async Task WhenRiderIsUnavailable_ItFinishes()
    {
        var task = Unreachable().DiscoverAndRegisterAsync(Engine());

        Assert.That(await Task.WhenAny(task, Task.Delay(5000)), Is.SameAs(task));
    }

    /// <summary>With the setting off, starting discovery does nothing and doesn't throw.</summary>
    [Test]
    public void Off_StartsNothing() =>
        Assert.DoesNotThrow(() => new RiderToolDiscovery(OffAt("http://localhost:99999")).Start(Engine()));

    /// <summary>Settings that point at an address but turn discovery off.</summary>
    private static RiderOptions OffAt(string endpoint) => new()
    {
        Endpoint = endpoint,
        AutoDiscover = false
    };
}
