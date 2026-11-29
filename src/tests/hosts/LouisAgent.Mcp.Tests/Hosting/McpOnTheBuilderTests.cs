using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Mcp.Tests.Hosting;

/// <summary>
/// The MCP server runs on the host the builder made (Louis's pick C4 of #604's review): it serves the host's own
/// catalogue and services, never asks for the context since its client brings the model, and disposes the host it was
/// given once it is done. The transport itself reads the process's own stdin, so the test reaches it through the
/// function that serves.
/// </summary>
public class McpOnTheBuilderTests
{
    /// <summary>The server is handed the host's own catalogue and services, and the host is disposed after.</summary>
    [Test]
    public async Task TheServer_ServesTheHostsOwnParts_AndDisposesTheHost()
    {
        var whole = new AgentCatalog([], []);
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(agent => agent.AddCatalog(whole));
        var disposed = new DisposeRecord();
        // Made by the container, since it disposes only what it made, and made now, so the host has it to dispose.
        builder.Services.AddSingleton(_ => disposed);
        var host = builder.Build();
        host.Services.GetRequiredService<DisposeRecord>();
        var hostsServices = host.Services.GetRequiredService<HostServices>();
        var served = new List<(AgentCatalog Catalog, HostServices? Services)>();

        await host.RunMcpAsync([], (_, catalog, services) =>
        {
            served.Add((catalog, services));
            return Task.CompletedTask;
        });

        Assert.Multiple(() =>
        {
            Assert.That(served, Has.Count.EqualTo(1));
            Assert.That(served[0].Catalog, Is.SameAs(whole));
            Assert.That(served[0].Services, Is.SameAs(hostsServices));
            Assert.That(disposed.Done, Is.True, "the host was disposed");
        });
    }

    /// <summary>Something the host holds, which notes when the host disposes it.</summary>
    private sealed class DisposeRecord : IDisposable
    {
        public bool Done { get; private set; }

        public void Dispose() => Done = true;
    }
}
