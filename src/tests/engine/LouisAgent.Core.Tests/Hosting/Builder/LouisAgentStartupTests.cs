using LouisAgent.Composition.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// F140.1, step 4: <c>AddLouisAgent</c> on .NET's real host builder registers what the builder made: the catalogue
/// and the services at once, so a broken catalogue stops the program before anything runs, and the host's context
/// built only when something first asks for it, so the MCP host can skip the model.
/// </summary>
public class LouisAgentStartupTests
{
    /// <summary>The host gives the builder's catalogue, the same one each time it is asked.</summary>
    [Test]
    public void TheCatalogue_IsTheBuildersOwn_AndOne()
    {
        var whole = new AgentCatalog([], []);
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(agent => agent.AddCatalog(whole).Telemetry(NoTelemetry.Instance));

        using var host = builder.Build();
        var first = host.Services.GetRequiredService<HostServices>();
        var second = host.Services.GetRequiredService<HostServices>();

        Assert.Multiple(() =>
        {
            Assert.That(host.Services.GetRequiredService<AgentCatalog>(), Is.SameAs(whole));
            Assert.That(second, Is.SameAs(first), "one HostServices");
            Assert.That(first.Telemetry, Is.SameAs(NoTelemetry.Instance), "the builder's own");
        });
    }

    /// <summary>The host's context is a singleton built by a factory when first asked, never at start-up.</summary>
    [Test]
    public void TheContext_IsBuiltWhenFirstAsked()
    {
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(_ => { });

        var context = builder.Services.Single(service => service.ServiceType == typeof(AgentHostContext));

        Assert.Multiple(() =>
        {
            Assert.That(context.Lifetime, Is.EqualTo(ServiceLifetime.Singleton));
            Assert.That(context.ImplementationFactory, Is.Not.Null, "a factory, so nothing is built until asked");
            Assert.That(context.ImplementationInstance, Is.Null);
        });
    }

    /// <summary>A catalogue that breaks a rule stops <c>AddLouisAgent</c> itself, before the host is built.</summary>
    [Test]
    public void ABrokenCatalogue_StopsAddLouisAgentItself()
    {
        var builder = Host.CreateApplicationBuilder([]);

        Assert.Throws<AgentCatalogException>(() =>
            builder.AddLouisAgent(agent => agent.AddCatalog(AgentCatalog.CoreOnly).AddIdentity<NoIdentity>()));
    }

    /// <summary>
    /// An identity type, which a whole catalogue beside it refuses before it is ever built.
    /// </summary>
    private sealed class NoIdentity : IAgentIdentity
    {
        public string Name => "none";
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Packs => [];
    }
}
