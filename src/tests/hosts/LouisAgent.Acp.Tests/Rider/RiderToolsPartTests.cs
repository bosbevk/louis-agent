using LouisAgent.Acp.Rider;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Acp.Tests.Rider;

/// <summary>
/// <c>RiderTools()</c> names Rider's tools, found over its MCP server, on the builder, and binds Rider's settings the
/// way every part does: read from their section and checked as the host starts.
/// </summary>
public class RiderToolsPartTests
{
    /// <summary>The builder's services find their tools through Rider.</summary>
    [Test]
    public void RiderTools_IsTheDiscoveryTheServicesHold() =>
        Assert.That(new LouisAgentBuilder().RiderTools().BuildServices().Discovery, Is.TypeOf<RiderToolDiscovery>());

    /// <summary>The host's services hold Rider's settings as their section sets them.</summary>
    [Test]
    public void RidersSettings_AreTheHostsOptions() =>
        Assert.That(Bound(("Endpoint", "http://rider:1234/")).Endpoint, Is.EqualTo("http://rider:1234/"));

    /// <summary>An endpoint that isn't a web address stops the start, naming its key.</summary>
    [Test]
    public void AnEndpointThatIsntAnAddress_StopsTheStart_NamingIt() =>
        Assert.That(() => Bound(("Endpoint", "rider:1234")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Endpoint"));

    /// <summary>Rider's settings as the host's services hold them, over a configuration of these keys.</summary>
    private static RiderOptions Bound(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s =>
                KeyValuePair.Create<string, string?>($"{RiderOptions.Section}:{s.Key}", s.Value)))
            .Build();
        var agent = new LouisAgentBuilder(new ServiceCollection(), configuration).RiderTools();
        agent.Services.AddSingleton<IConfiguration>(configuration);
        using var provider = agent.Services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<RiderOptions>>().Value;
    }
}
